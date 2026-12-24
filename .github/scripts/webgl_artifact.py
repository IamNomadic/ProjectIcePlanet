"""Validate Unity WebGL output and stage only that output in the website."""

import argparse
import json
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET


DEBUG_MARKERS = ("_BurstDebugInformation_DoNotShip", "_BackUpThisFolder_ButDontShipItWithYourGame")
FILE_LIMIT = 100 * 1024 * 1024
SITE_LIMIT = 1024 * 1024 * 1024
UNITY_VERSION = "6000.5.8f1"


def check_project():
    version = Path("ProjectSettings/ProjectVersion.txt").read_text()
    if not re.search(rf"^m_EditorVersion: {re.escape(UNITY_VERSION)}$", version, re.MULTILINE):
        raise ValueError("Update the pinned cloud images and configuration check when changing Unity version.")
    manifest = json.loads(Path("Packages/manifest.json").read_text())
    if "com.unity.test-framework" not in manifest["dependencies"]:
        raise ValueError("The cloud tests require com.unity.test-framework.")
    settings = Path("ProjectSettings/ProjectSettings.asset").read_text()
    for key, value in (("webGLCompressionFormat", "2"), ("webGLThreadsSupport", "0")):
        if not re.search(rf"^\s+{key}: {value}$", settings, re.MULTILINE):
            raise ValueError(f"GitHub Pages pipeline requires {key}: {value}; see REMOTE_WEBGL.md.")
    scenes = Path("ProjectSettings/EditorBuildSettings.asset").read_text()
    enabled = re.findall(r"- enabled: 1\s+path: (.+)", scenes)
    if not enabled or enabled[0] != "Assets/Scenes/Title.unity":
        raise ValueError("The first enabled build scene must be Title.")
    for scene in enabled:
        if not Path(scene).is_file():
            raise ValueError(f"Missing enabled scene: {scene}")
    print(f"Project configuration checked for Unity {UNITY_VERSION}. This is not a Unity build.")


def shipping_files(root):
    for path in root.rglob("*"):
        if path.is_symlink():
            raise ValueError(f"Symlinks are not allowed in build output: {path}")
        if path.is_file() and not any(marker in part for part in path.relative_to(root).parts for marker in DEBUG_MARKERS):
            yield path


def check_tests(directory):
    runs = [ET.parse(path).getroot() for path in directory.rglob("*.xml")]
    runs = [run for run in runs if run.tag == "test-run"]
    if not runs or sum(int(run.attrib.get("total", "0")) for run in runs) == 0:
        raise ValueError("No Unity test results with discovered tests; check EditMode test discovery.")
    if any(run.attrib.get("result") != "Passed" or int(run.attrib.get("failed", "0")) for run in runs):
        raise ValueError("Unity test results did not pass; inspect unity-test-results.")
    print(f"Verified {sum(int(run.attrib['total']) for run in runs)} Unity tests.")


def check_build(directory):
    directory = directory.resolve(strict=True)
    entries = list(directory.rglob("index.html"))
    if len(entries) != 1:
        raise ValueError(f"Expected one WebGL index.html under {directory}, found {len(entries)}.")
    root = entries[0].parent
    files = list(shipping_files(root))
    for suffix in (".loader.js", ".framework.js", ".wasm", ".data"):
        if not any(path.name.endswith(suffix) and "Build" in path.relative_to(root).parts for path in files):
            raise ValueError(f"Missing uncompressed WebGL Build/*{suffix}.")
    total = 0
    for path in files:
        size = path.stat().st_size
        if size >= FILE_LIMIT:
            raise ValueError(f"{path.name} exceeds the pipeline's 100 MiB Git file budget; use compression or another delivery approach.")
        total += size
    if total >= SITE_LIMIT:
        raise ValueError("The game alone reaches GitHub Pages' 1 GiB site limit.")
    print(f"Validated {len(files)} shipping files, {total / 1024 / 1024:.1f} MiB, in {root}.")
    return root, files


def stage(directory, destination):
    root, files = check_build(directory)
    destination = destination.absolute()
    if destination.name != "permafrost-web" or destination.is_symlink():
        raise ValueError("Destination must be a non-symlink permafrost-web directory.")
    site = destination.parent.resolve(strict=True)
    if not (site / "play-permafrost.html").is_file() or not (site / ".git").exists():
        raise ValueError("Destination must belong to a checked-out website with play-permafrost.html.")
    if root == destination.resolve() or destination.resolve() in root.parents or root in destination.resolve().parents:
        raise ValueError("Build source and website destination must not overlap.")
    if destination.exists():
        shutil.rmtree(destination)
    destination.mkdir()
    for path in files:
        target = destination / path.relative_to(root)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, target)
    site_size = sum(path.stat().st_size for path in site.rglob("*") if path.is_file() and ".git" not in path.relative_to(site).parts)
    if site_size >= SITE_LIMIT:
        raise ValueError("The assembled website reaches GitHub Pages' 1 GiB site limit.")
    print(f"Staged game in {destination}; assembled website is {site_size / 1024 / 1024:.1f} MiB.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)
    subparsers.add_parser("project")
    build_parser = subparsers.add_parser("build")
    build_parser.add_argument("directory", type=Path)
    tests_parser = subparsers.add_parser("tests")
    tests_parser.add_argument("directory", type=Path)
    stage_parser = subparsers.add_parser("stage")
    stage_parser.add_argument("directory", type=Path)
    stage_parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    if args.command == "project":
        check_project()
    elif args.command == "build":
        check_build(args.directory)
    elif args.command == "tests":
        check_tests(args.directory)
    else:
        stage(args.directory, args.destination)


if __name__ == "__main__":
    main()
