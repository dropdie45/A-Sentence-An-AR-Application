using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

/// <summary>
/// 豆包流式语音识别 2.0 WebSocket 客户端。
/// 负责协议、鉴权和收发状态机，不在异步线程中访问 Unity 对象。
/// </summary>
public sealed class DoubaoStreamingAsrClient : IDisposable
{
    public sealed class ClientEvent
    {
        public string Text;
        public string Error;
        public bool IsFinal;
    }

    private sealed class AudioPacket
    {
        public byte[] Pcm;
        public bool IsLast;
    }

    private const int FullClientRequest = 0x1;
    private const int AudioOnlyRequest = 0x2;
    private const int FullServerResponse = 0x9;
    private const int ServerAck = 0xB;
    private const int ServerError = 0xF;

    private readonly ConcurrentQueue<AudioPacket> audioPackets =
        new ConcurrentQueue<AudioPacket>();
    private readonly ConcurrentQueue<ClientEvent> events =
        new ConcurrentQueue<ClientEvent>();
    private readonly SemaphoreSlim audioSignal = new SemaphoreSlim(0);
    private readonly CancellationTokenSource cancellation = new CancellationTokenSource();

    private ClientWebSocket socket;
    private Task runTask;
    private bool completionQueued;
    private int disposeQueued;
    private volatile bool closed;

    private volatile bool isReady;
    public bool IsReady { get { return isReady; } }

    public void Begin(string url, string apiKey, string resourceId, string uid)
    {
        if (runTask != null)
        {
            throw new InvalidOperationException("ASR 客户端已经启动。");
        }

        runTask = Task.Run(() => RunAsync(url, apiKey, resourceId, uid, cancellation.Token));
    }

    public void EnqueueAudio(byte[] pcm)
    {
        if (pcm == null || pcm.Length == 0 || completionQueued || closed || Volatile.Read(ref disposeQueued) != 0)
        {
            return;
        }

        if (audioPackets.Count >= 100)
        {
            QueueError("识别网络发送积压，请检查网络后重试。");
            return;
        }

        audioPackets.Enqueue(new AudioPacket { Pcm = pcm, IsLast = false });
        try { audioSignal.Release(); } catch (ObjectDisposedException) { }
    }

    public void BeginLegacy(string url, string appId, string accessToken, string resourceId, string uid)
    {
        if (runTask != null) throw new InvalidOperationException("ASR 客户端已经启动。");
        runTask = Task.Run(() => RunAsync(url, null, resourceId, uid, cancellation.Token, appId, accessToken));
    }

    public void CompleteAudio(byte[] finalPcm)
    {
        if (completionQueued || closed || Volatile.Read(ref disposeQueued) != 0)
        {
            return;
        }

        completionQueued = true;
        // Update 可能已发送全部采样；使用 20ms 静音生成合法的非空 Gzip 结束包。
        if (finalPcm == null || finalPcm.Length == 0)
        {
            finalPcm = new byte[640];
        }

        audioPackets.Enqueue(new AudioPacket { Pcm = finalPcm, IsLast = true });
        try { audioSignal.Release(); } catch (ObjectDisposedException) { }
    }

    public bool TryDequeueEvent(out ClientEvent clientEvent)
    {
        return events.TryDequeue(out clientEvent);
    }

    private async Task RunAsync(string url, string apiKey, string resourceId,
        string uid, CancellationToken token, string appId = null, string accessToken = null)
    {
        try
        {
            cancellation.CancelAfter(TimeSpan.FromSeconds(15));
            socket = new ClientWebSocket();
            string requestId = Guid.NewGuid().ToString();
            if (!string.IsNullOrWhiteSpace(apiKey)) socket.Options.SetRequestHeader("X-Api-Key", apiKey);
            else
            {
                socket.Options.SetRequestHeader("X-Api-App-Key", appId);
                socket.Options.SetRequestHeader("X-Api-Access-Key", accessToken);
            }
            socket.Options.SetRequestHeader("X-Api-Resource-Id", resourceId);
            socket.Options.SetRequestHeader("X-Api-Connect-Id", requestId);
            socket.Options.SetRequestHeader("X-Api-Request-Id", requestId);

            await socket.ConnectAsync(new Uri(url), token);

            JObject request = new JObject
            {
                ["user"] = new JObject
                {
                    ["uid"] = string.IsNullOrEmpty(uid) ? requestId : uid
                },
                ["audio"] = new JObject
                {
                    ["format"] = "pcm",
                    ["codec"] = "raw",
                    ["rate"] = 16000,
                    ["bits"] = 16,
                    ["channel"] = 1
                },
                ["request"] = new JObject
                {
                    ["model_name"] = "bigmodel",
                    ["result_type"] = "full",
                    ["show_utterances"] = true,
                    ["enable_itn"] = true,
                    ["enable_punc"] = true,
                    ["enable_ddc"] = false,
                    ["end_window_size"] = 800,
                    ["force_to_speech_time"] = 1000
                }
            };

            byte[] initJson = Encoding.UTF8.GetBytes(
                request.ToString(Newtonsoft.Json.Formatting.None));
            byte[] initPayload = Gzip(initJson);
            await SendAsync(BuildFrame(FullClientRequest, 0x1, 0x1, 0x1,
                initPayload, 1), token);

            // 服务端确认并校验初始化参数之后，才允许音频发送循环启动。
            byte[] firstFrame = await ReceiveMessageAsync(token);
            if (!ParseServerFrame(firstFrame, false))
            {
                QueueError("语音识别初始化未通过。");
                return;
            }

            cancellation.CancelAfter(Timeout.Infinite);
            isReady = true;
            Task sender = SendLoopAsync(token);
            Task receiver = ReceiveLoopAsync(token);
            try
            {
                Task first = await Task.WhenAny(sender, receiver);
                await first;
                if (first == sender) await receiver;
            }
            finally
            {
                cancellation.Cancel();
                try { await Task.WhenAll(sender, receiver); } catch (Exception) { }
            }
        }
        catch (OperationCanceledException)
        {
            if (Volatile.Read(ref disposeQueued) == 0)
                QueueError("语音识别连接或结果等待超时。");
        }
        catch (Exception exception)
        {
            QueueError("流式语音识别连接失败：" + exception.Message);
        }
        finally
        {
            closed = true;
            isReady = false;
            cancellation.Cancel();
            await CloseSocketAsync();
            audioSignal.Dispose();
            cancellation.Dispose();
        }
    }

    private async Task SendLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await audioSignal.WaitAsync(token);
            AudioPacket packet;
            while (audioPackets.TryDequeue(out packet))
            {
                byte[] compressed = Gzip(packet.Pcm);
                int flags = packet.IsLast ? 0x2 : 0x0;
                byte[] frame = BuildFrame(AudioOnlyRequest, flags, 0x0, 0x1,
                    compressed, null);
                await SendAsync(frame, token);
                if (packet.IsLast)
                {
                    cancellation.CancelAfter(TimeSpan.FromSeconds(20));
                    return;
                }
            }
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && socket != null &&
               socket.State == WebSocketState.Open)
        {
            byte[] frame = await ReceiveMessageAsync(token);
            if (!ParseServerFrame(frame, true))
            {
                return;
            }
        }
    }

    private bool ParseServerFrame(byte[] frame, bool emitText)
    {
        if (frame == null || frame.Length < 8)
        {
            QueueError("流式语音识别返回了无效数据。");
            return false;
        }

        int headerSize = (frame[0] & 0x0F) * 4;
        int messageType = frame[1] >> 4;
        int flags = frame[1] & 0x0F;
        bool compressed = (frame[2] & 0x0F) == 0x1;
        int offset = headerSize;
        if (offset < 4 || offset > frame.Length)
        {
            QueueError("流式语音识别返回了无效帧头。");
            return false;
        }

        if ((flags & 0x1) != 0)
        {
            if (offset + 4 > frame.Length)
            {
                QueueError("识别响应序号不完整。");
                return false;
            }

            offset += 4;
        }

        int serviceCode = 0;
        int payloadSize;
        if (messageType == FullServerResponse)
        {
            if (!TryReadInt32(frame, ref offset, out payloadSize))
            {
                QueueError("识别响应缺少负载长度。");
                return false;
            }
        }
        else if (messageType == ServerAck)
        {
            int ignored;
            if (!TryReadInt32(frame, ref offset, out ignored))
            {
                return true;
            }

            if (!TryReadInt32(frame, ref offset, out payloadSize))
            {
                return true;
            }
        }
        else if (messageType == ServerError)
        {
            if (!TryReadInt32(frame, ref offset, out serviceCode) ||
                !TryReadInt32(frame, ref offset, out payloadSize))
            {
                QueueError("识别错误响应不完整。");
                return false;
            }
        }
        else
        {
            return true;
        }

        if (payloadSize < 0 || offset + payloadSize > frame.Length)
        {
            QueueError("流式语音识别返回的数据长度无效。");
            return false;
        }

        byte[] payload = new byte[payloadSize];
        Buffer.BlockCopy(frame, offset, payload, 0, payloadSize);
        if (compressed)
        {
            payload = Gunzip(payload);
        }

        string jsonText = Encoding.UTF8.GetString(payload);
        if (messageType == ServerError)
        {
            QueueError("流式语音识别服务错误（" + serviceCode + "）：" +
                       ReadError(jsonText));
            return false;
        }

        if (!emitText || string.IsNullOrEmpty(jsonText))
        {
            return true;
        }

        try
        {
            JObject json = JObject.Parse(jsonText);
            string text = (string)json["result"]?["text"] ?? string.Empty;
            bool isFinal = (flags & 0x2) != 0;
            if (!string.IsNullOrWhiteSpace(text) || isFinal)
            {
                events.Enqueue(new ClientEvent
                {
                    Text = text.Trim(),
                    IsFinal = isFinal
                });
            }

            return !isFinal;
        }
        catch (Exception exception)
        {
            QueueError("无法解析流式识别结果：" + exception.Message);
            return false;
        }
    }

    private static string ReadError(string jsonText)
    {
        try
        {
            JObject json = JObject.Parse(jsonText);
            return (string)json["message"] ?? (string)json["error"] ?? jsonText;
        }
        catch
        {
            return jsonText;
        }
    }

    private void QueueError(string message)
    {
        events.Enqueue(new ClientEvent { Error = message, IsFinal = true });
    }

    private async Task SendAsync(byte[] data, CancellationToken token)
    {
        await socket.SendAsync(new ArraySegment<byte>(data),
            WebSocketMessageType.Binary, true, token);
    }

    private async Task<byte[]> ReceiveMessageAsync(CancellationToken token)
    {
        using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            byte[] buffer = new byte[8192];
            using (MemoryStream stream = new MemoryStream())
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        throw new WebSocketException("服务器关闭了语音识别连接。");
                    }

                    stream.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                return stream.ToArray();
            }
        }
    }

    private static byte[] BuildFrame(int messageType, int flags, int serialization,
        int compression, byte[] payload, int? sequence)
    {
        if (payload == null)
        {
            payload = new byte[0];
        }

        int size = 4 + (sequence.HasValue ? 4 : 0) + 4 + payload.Length;
        byte[] frame = new byte[size];
        int offset = 0;
        frame[offset++] = 0x11;
        frame[offset++] = (byte)((messageType << 4) | flags);
        frame[offset++] = (byte)((serialization << 4) | compression);
        frame[offset++] = 0x00;
        if (sequence.HasValue)
        {
            WriteInt32(frame, ref offset, sequence.Value);
        }

        WriteInt32(frame, ref offset, payload.Length);
        Buffer.BlockCopy(payload, 0, frame, offset, payload.Length);
        return frame;
    }

    private static byte[] Gzip(byte[] data)
    {
        using (MemoryStream output = new MemoryStream())
        {
            using (GZipStream gzip = new GZipStream(output, CompressionMode.Compress, true))
            {
                gzip.Write(data, 0, data.Length);
            }

            return output.ToArray();
        }
    }

    private static byte[] Gunzip(byte[] data)
    {
        using (MemoryStream input = new MemoryStream(data))
        using (GZipStream gzip = new GZipStream(input, CompressionMode.Decompress))
        using (MemoryStream output = new MemoryStream())
        {
            gzip.CopyTo(output);
            return output.ToArray();
        }
    }

    private static void WriteInt32(byte[] target, ref int offset, int value)
    {
        target[offset++] = (byte)(value >> 24);
        target[offset++] = (byte)(value >> 16);
        target[offset++] = (byte)(value >> 8);
        target[offset++] = (byte)value;
    }

    private static bool TryReadInt32(byte[] source, ref int offset, out int value)
    {
        value = 0;
        if (offset + 4 > source.Length)
        {
            return false;
        }

        value = (source[offset] << 24) | (source[offset + 1] << 16) |
                (source[offset + 2] << 8) | source[offset + 3];
        offset += 4;
        return true;
    }

    private async Task CloseSocketAsync()
    {
        using (CancellationTokenSource closeTimeout = new CancellationTokenSource(3000))
        {
            ClientWebSocket active = socket;
            socket = null;
            try
            {
                if (active != null && active.State == WebSocketState.Open)
                {
                    await active.CloseAsync(WebSocketCloseStatus.NormalClosure,
                        string.Empty, closeTimeout.Token);
                }
            }
            catch
            {
            }

            if (active != null)
            {
                active.Dispose();
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposeQueued, 1) != 0)
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                cancellation.Cancel();
            }
            catch
            {
            }

            try
            {
                audioSignal.Release();
            }
            catch
            {
            }
        });
    }
}

