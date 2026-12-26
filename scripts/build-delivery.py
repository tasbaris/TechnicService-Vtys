#!/usr/bin/env python3
"""Build a source + SQL submission archive; exclude local state and verify hashes."""
from pathlib import Path
import hashlib
import json
import subprocess
import zipfile

root = Path(__file__).resolve().parent.parent
roots = ("TechnicalService", "docs", "scripts", "tests", "delivery")
excluded = {"bin", "obj", "__pycache__", ".git", ".vs", "TestResults", "artifacts"}
allowed = {".cs", ".csproj", ".cshtml", ".json", ".sql", ".md", ".sh", ".py", ".css", ".js", ".map", ".png", ".jpg", ".jpeg", ".svg", ".ico", ".woff", ".woff2", ".ttf", ".txt"}
files = []
for folder in roots:
    for path in (root / folder).rglob("*"):
        relative = path.relative_to(root)
        if not path.is_file() or path.is_symlink() or any(part in excluded or part.startswith(".") for part in relative.parts):
            continue
        if path.suffix.lower() in allowed and relative.as_posix() != "delivery/manifest.json":
            files.append(relative)
for name in ("README.md", "global.json", ".gitattributes", ".gitignore"):
    if (root / name).is_file():
        files.append(Path(name))
files = sorted(set(files), key=lambda p: p.as_posix())
required = ("delivery/schema.sql", "delivery/demo-data.sql", "delivery/README.md", "docs/final-technical-report.md", "docs/day20-clean-install-results.md", "docs/demo-script.md", "TechnicalService/TechnicalService.csproj")
for name in required:
    if Path(name) not in files or (root / name).stat().st_size == 0:
        raise RuntimeError("Missing required delivery file: " + name)
for path in (root / "TechnicalService").glob("appsettings*.json"):
    config = json.loads(path.read_text(encoding="utf-8-sig"))
    if any(config.get("ConnectionStrings", {}).values()):
        raise RuntimeError("Move local connection strings to user-secrets before packaging: " + path.name)
revision = subprocess.check_output(["/usr/bin/git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
manifest = {"format": 1, "base_commit": revision, "contents": "Source working tree plus clean demo SQL; manifest hashes identify the exact submitted files.",
            "files": [{"path": path.as_posix(), "sha256": hashlib.sha256((root / path).read_bytes()).hexdigest()} for path in files]}
manifest_path = root / "delivery/manifest.json"
manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n")
output = root / "artifacts"
output.mkdir(exist_ok=True)
archive = output / "TechnicalService-delivery.zip"
prefix = "TechnicalService-delivery/"
with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as bundle:
    for path in files + [Path("delivery/manifest.json")]:
        bundle.write(root / path, prefix + path.as_posix())
with zipfile.ZipFile(archive) as bundle:
    if bundle.testzip() is not None:
        raise RuntimeError("Archive CRC validation failed")
    for entry in manifest["files"]:
        actual = hashlib.sha256(bundle.read(prefix + entry["path"])).hexdigest()
        if actual != entry["sha256"]:
            raise RuntimeError("Archive SHA-256 verification failed: " + entry["path"])
checksum = hashlib.sha256(archive.read_bytes()).hexdigest()
(output / "TechnicalService-delivery.zip.sha256").write_text(checksum + "  " + archive.name + "\n")
print(f"Verified {len(files)} files and manifest; archive CRC and all SHA-256 checks passed.")
print(str(archive))
