"""Rebuild the embedded index from the pinned upstream package, never its assets."""
from hashlib import sha256
from pathlib import Path
import json
import re
import struct
import sys
from zipfile import ZipFile, ZIP_DEFLATED

PACKAGE = "721027bc17c9a58de72feb0058d8d18ecbb56d6fa0617f44d17ef53d5df9737e"
PREFIX = "contentFiles/any/any/Assets/Map/Teyvat/"
METADATA = re.compile(r"(city.*_info|layer_map.*info.*|template_match_studio_(cities|layers))\.json")


def generate(package):
    digest = sha256()
    with package.open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(chunk)
    if digest.hexdigest() != PACKAGE:
        raise ValueError("Expected BetterGI.Assets.Map 1.0.28 from NuGet")
    with ZipFile(package) as archive, package.open("rb") as source:
        metadata = [name[len(PREFIX):] for name in archive.namelist()
                    if name.startswith(PREFIX) and METADATA.fullmatch(name[len(PREFIX):])]
        layers = {entry["LayerId"] + "_gray.webp" for name in metadata
                  for entry in json.loads(archive.read(PREFIX + name))}
        for name in ["Teyvat_0_256.png"] + sorted(metadata) + sorted(layers):
            item = archive.getinfo(PREFIX + name)
            if item.compress_type != ZIP_DEFLATED:
                raise ValueError("Expected deflate")
            source.seek(item.header_offset + 26)
            filename, extra = struct.unpack("<HH", source.read(4))
            start = source.tell() + filename + extra
            data = archive.read(item)
            # NuGet packs CRLF, git uses LF. Store the same canonical bytes.
            canonical = data.replace(b"\r\n", b"\n") if name.endswith(".json") else data
            yield f"{name}\t{len(canonical)}\t{sha256(canonical).hexdigest()}\t{start}\t{item.compress_size}\t{len(data)}\n"


if __name__ == "__main__":
    output = Path(__file__).resolve().parents[1] / "src/Maps/teyvat.tsv"
    output.parent.mkdir(exist_ok=True)
    output.write_bytes("".join(generate(Path(sys.argv[1]))).encode("ascii"))
