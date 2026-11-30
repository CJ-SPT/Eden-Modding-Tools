"""Reconstruct Python 2.7 modules from Eden's original build-3662168 archive."""

import argparse
from concurrent.futures import ProcessPoolExecutor
from contextlib import nullcontext, redirect_stderr, redirect_stdout
from fnmatch import fnmatchcase
import hashlib
from importlib import import_module
from importlib.metadata import version
from io import BytesIO, StringIO
import json
import os
from pathlib import Path
import sys
from zipfile import BadZipFile, ZipFile
import zlib


BUILD = 3662168
ARCHIVE_SHA256 = "37fb2af4fa0ec5c8fa320f34cd28c8b7dbf4917418336b38cba20a7860db0368"
PYTHON27_MAGIC = bytes.fromhex("03f30d0a")
ROUTE_INVENTORY_FILENAME = "routes.json"
MODULES_PER_BATCH = 100
MAX_WORKERS = 8


def open_original(source):
    candidates = (source / ".eden-original-code.ccp", source / "tq/code.ccp") if source.is_dir() else (source,)
    for candidate in candidates:
        try:
            stream = candidate.open("rb")
        except FileNotFoundError:
            continue
        try:
            if hashlib.file_digest(stream, "sha256").hexdigest() == ARCHIVE_SHA256:
                stream.seek(0)
                return stream
        except BaseException:
            stream.close()
            raise
        stream.close()
    raise ValueError(
        f"Select the original build-{BUILD} code.ccp, its .eden-original-code.ccp backup, or its installation folder."
    )


def reconstruct(name, bytecode):
    from uncompyle6.main import decompile
    from xdis.load import load_module_from_file_object

    source = StringIO()
    try:
        # Some decompiler diagnostics bypass its output stream.
        with redirect_stdout(StringIO()), redirect_stderr(StringIO()):
            code_objects = {}
            bytecode_version, timestamp, magic, code, pypy, size, _ = load_module_from_file_object(
                BytesIO(bytecode), filename=name, code_objects=code_objects
            )
            result = decompile(
                code,
                bytecode_version,
                out=source,
                timestamp=timestamp,
                magic_int=magic,
                is_pypy=pypy,
                source_size=size,
                code_objects=code_objects,
                source_encoding="utf-8",
            )
            if result is None:
                raise ValueError("The decompiler returned no source.")
    except Exception as error:
        return None, f"{type(error).__name__}: {error}".strip()
    return source.getvalue(), None


def read_bytecode(archive, entry):
    # Read the ZipInfo itself so repeated names retain their respective bytes.
    bytecode = zlib.decompress(archive.read(entry))
    if bytecode[:4] != PYTHON27_MAGIC:
        raise ValueError(f"Unexpected bytecode header in {entry.filename}.")
    return bytecode


def read_route_inventory():
    path = Path(__file__).with_name(ROUTE_INVENTORY_FILENAME)
    inventory = path.read_bytes()
    try:
        metadata = json.loads(inventory)["metadata"]
        build = metadata["client_build"]
        archive_hash = metadata["archive_sha256"]
    except (ValueError, KeyError, TypeError) as error:
        raise ValueError("The SDK's bundled client route inventory is invalid.") from error
    if build != BUILD or archive_hash != ARCHIVE_SHA256:
        raise ValueError("The SDK's bundled client route inventory does not match the original archive.")
    return inventory


def export_modules(archive, output, pattern):
    try:
        import_module("uncompyle6.main")
    except ImportError as error:
        raise ValueError(
            "Install uncompyle6 with the SDK's Python interpreter: python -m pip install uncompyle6==3.9.3"
        ) from error

    entries = [
        (archive_index, entry)
        for archive_index, entry in enumerate(archive.infolist(), 1)
        if entry.filename.endswith(".pyj") and fnmatchcase(entry.filename, pattern)
    ]
    if not entries:
        raise ValueError(f"No .pyj entries match {pattern!r}. Use archive paths with forward slashes.")
    routes = read_route_inventory()
    output.mkdir(parents=True)
    print(f"Processing {len(entries):,} client modules…", flush=True)

    # Keep the entry returned by normal ZIP name lookup in the primary tree.
    primary = {entry.filename: archive_index for archive_index, entry in entries}
    duplicates = []
    failures = []
    workers = min(MAX_WORKERS, os.cpu_count() or 1)
    pool = ProcessPoolExecutor(max_workers=workers) if workers > 1 and len(entries) >= MODULES_PER_BATCH else nullcontext()
    with pool as executor:
        for offset in range(0, len(entries), MODULES_PER_BATCH):
            batch = entries[offset:offset + MODULES_PER_BATCH]
            names = [entry.filename for _, entry in batch]
            payloads = [read_bytecode(archive, entry) for _, entry in batch]
            transform = map if executor is None else executor.map
            results = transform(reconstruct, names, payloads)
            for (archive_index, entry), bytecode, (source, error) in zip(batch, payloads, results, strict=True):
                name = entry.filename
                relative = Path("source", name)
                if archive_index != primary[name]:
                    relative = Path("duplicates", str(archive_index), name)
                    duplicates.append({
                        "module": name, "archiveIndex": archive_index, "directory": relative.parent.as_posix(),
                    })
                destination = output / relative
                destination.parent.mkdir(parents=True, exist_ok=True)
                if source is None:
                    destination.with_suffix(".pyc").write_bytes(bytecode)
                    failures.append({
                        "module": name, "bytecode": relative.with_suffix(".pyc").as_posix(), "error": error,
                    })
                else:
                    destination.with_suffix(".py").write_text(source, encoding="utf-8", newline="\n")
            if len(entries) >= MODULES_PER_BATCH:
                processed = offset + len(batch)
                print(f"Processed {processed:,} of {len(entries):,} modules…", flush=True)

    reconstructed = len(entries) - len(failures)
    report = {
        "clientBuild": BUILD,
        "archiveSha256": ARCHIVE_SHA256,
        "pattern": pattern,
        "uncompyle6": version("uncompyle6"),
        "xdis": version("xdis"),
        "entries": len(entries),
        "reconstructed": reconstructed,
        "duplicates": duplicates,
        "failures": failures,
    }
    (output / ROUTE_INVENTORY_FILENAME).write_bytes(routes)
    (output / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(
        f"Exported {reconstructed:,} source files and {len(failures):,} bytecode fallbacks. "
        f"Report and route inventory at {output}"
    )


def main():
    if sys.version_info < (3, 11):
        sys.exit("The client source exporter requires Python 3.11 or later. Set EDEN_PYTHON to that interpreter.")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("pattern", nargs="?", default="*.pyj")
    args = parser.parse_args()
    try:
        with open_original(args.source) as stream, ZipFile(stream) as archive:
            export_modules(archive, args.output, args.pattern)
    except FileExistsError:
        sys.exit(f"Choose a new output folder. The path already exists: {args.output}")
    except (OSError, ValueError, BadZipFile, zlib.error) as error:
        sys.exit(str(error))


if __name__ == "__main__":
    main()
