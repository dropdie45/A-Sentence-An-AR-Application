"""Generate dependency lists for Unity to export as custom packages."""
import re
from pathlib import Path

ASSETS = Path("Assets")
ROOT = ASSETS / "LabPlugins"
OUTPUT = Path(__file__).resolve().parent
GUID = re.compile(rb"\bguid: ([0-9a-f]{32})")
META_GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
BUILT_IN = {
    b"0000000000000000e000000000000000",  # Unity built-in resources
    b"0000000000000000f000000000000000",  # Unity built-in shaders
    b"f4688fdb7df04437aeb418b961361dc5",  # TMP package
    b"9541d86e2fd84c1d9990edf0852d74ab",  # TMP package
    b"2705215ac5b84b70bacc50632be6e391",  # TMP settings
    b"71c1514a6bd24e1e882cebbe1904ce04",  # TMP font asset
    b"84a92b25f83d49b9bc132d206b370281",  # TMP sprite asset
    b"ab2114bdc8544297b417dfefe9f1e410",  # TMP style sheet
    b"f5f67c52d1564df4a8936ccd202a3bd8",  # UnityEngine.UI DLL
    b"f70555f144d8491a825f0804e09c671c",  # UnityEngine.UI DLL
}
SERIALIZED = {".unity", ".prefab", ".asset", ".mat", ".controller", ".anim",
              ".overrideController", ".mask", ".renderTexture", ".spriteatlas"}


def guid_for(path):
    return META_GUID.search(path.read_bytes()).group(1)


def files_under(path):
    return {p for p in path.rglob("*") if p.is_file() and not p.name.endswith(".meta")}


def assets_for(module, index):
    shared = ROOT / "Shared"
    tmp = ASSETS / "TextMesh Pro"
    files = files_under(ROOT / module) | files_under(shared / "Runtime")
    files |= files_under(shared / "Resources") | files_under(shared / "ThirdParty")
    files |= files_under(tmp / "Resources") | files_under(tmp / "Fonts") | files_under(tmp / "Sprites")
    pending = list(files)
    while pending:
        path = pending.pop()
        meta = Path(str(path) + ".meta")
        references = set(GUID.findall(meta.read_bytes()))
        if path.suffix in SERIALIZED:
            data = path.read_bytes()
            if data.startswith(b"%YAML"):
                references.update(GUID.findall(data))
        for guid in references - BUILT_IN:
            dep = index.get(guid)
            if dep is None or not dep.exists():
                raise ValueError(f"{path} has unresolved asset GUID {guid.decode()}")
            if dep.is_relative_to(ROOT / "Legacy"):
                raise ValueError(f"{path} depends on legacy asset {dep}")
            other = "AI" if module == "UI" else "UI"
            if dep.is_relative_to(ROOT / other):
                raise ValueError(f"{path} depends on the other plugin at {dep}")
            if dep not in files:
                files.add(dep)
                pending.append(dep)
    return files


def main():
    index = {}
    for meta in ASSETS.rglob("*.meta"):
        guid = guid_for(meta)
        path = meta.with_suffix("")
        if guid in index:
            raise ValueError(f"Duplicate asset GUID: {path} and {index[guid]}")
        index[guid] = path
    contents = {module: assets_for(module, index) for module in ("UI", "AI")}
    for module, files in contents.items():
        output = OUTPUT / f"{module}-assets.txt"
        output.write_text("".join(path.as_posix() + "\n" for path in sorted(files)), encoding="utf-8")
        print(f"{output}: {len(files)} assets")


if __name__ == "__main__":
    main()


