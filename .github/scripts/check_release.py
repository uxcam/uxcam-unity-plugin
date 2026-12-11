#!/usr/bin/env python3
"""Checks that a version is ready to release and, with --summary, writes what the release contains.

Run from the root of the repository: check_release.py VERSION [--summary FILE]
"""
import argparse
import json
import re
import subprocess
import sys
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
from pathlib import Path

PACKAGE = "com.uxcam.unity"
DEPENDENCIES = f"{PACKAGE}/Editor/UXCamDependencies.xml"


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True)


def fetch(url, method="GET"):
    """The content at url, or None if it doesn't exist. Raises if that can't be told."""
    for attempt in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, method=method), timeout=30) as response:
                return response.read() if method == "GET" else b""
        except urllib.error.HTTPError as error:
            # Amazon S3 answers 403 for a file that doesn't exist when listing is off.
            if error.code in (403, 404, 410):
                return None
            failure = error
        except OSError as error:
            failure = error
        time.sleep(2 * (attempt + 1))
    raise RuntimeError(f"{url}: {failure}")


def has_tag(remote, tag):
    result = git("ls-remote", "--tags", remote, f"refs/tags/{tag}")
    if result.returncode != 0:
        raise RuntimeError(f"{remote}: {result.stderr.strip()}")
    return bool(result.stdout.strip())


class NativeSdks:
    """The native SDKs that UXCamDependencies.xml asks for."""

    def __init__(self, xml):
        root = ET.fromstring(xml)
        package = next(p for p in root.iter("remoteSwiftPackage") if "uxcam-ios" in p.get("url"))
        self.ios, self.ios_url = package.get("version"), package.get("url")
        spec = next(p.get("spec") for p in root.iter("androidPackage") if p.get("spec").startswith("com.uxcam:uxcam:"))
        self.android = spec.rsplit(":", 1)[1]
        self.repositories = [r.text.strip().rstrip("/") for r in root.iter("repository")]

    def missing_ios(self):
        if not has_tag(self.ios_url, self.ios):
            return [f"UXCam iOS {self.ios} has no tag in {self.ios_url}."]
        base = self.ios_url.removesuffix(".git").replace("https://github.com/", "https://raw.githubusercontent.com/")
        manifest = (fetch(f"{base}/{self.ios}/Package.swift") or b"").decode()
        archives = [url.replace(r"\(version)", self.ios) for url in re.findall(r'url:\s*"([^"]+\.zip)"', manifest)]
        if not archives:
            return [f"UXCam iOS {self.ios} has no Package.swift that names its download."]
        return [f"UXCam iOS {self.ios} can't be downloaded: {url}" for url in archives if fetch(url, "HEAD") is None]

    def missing_android(self):
        return self._missing_maven("uxcam", self.android)

    def _missing_maven(self, name, version):
        for repository in self.repositories:
            base = f"{repository}/com/uxcam/{name}/{version}/{name}-{version}"
            pom = fetch(f"{base}.pom")
            if pom is None or fetch(f"{base}.aar", "HEAD") is None:
                continue
            # The SDK is split into several libraries, which the pom lists.
            missing = []
            for dependency in ET.fromstring(pom).findall(".//{*}dependency"):
                if dependency.findtext("{*}groupId") == "com.uxcam":
                    missing += self._missing_maven(dependency.findtext("{*}artifactId"), dependency.findtext("{*}version"))
            return missing
        return [f"com.uxcam:{name}:{version} isn't in {' or '.join(self.repositories)}."]


def read(path):
    return Path(path).read_text(encoding="utf-8")


def changelog_entry(version):
    entry = re.search(rf"^## \[{re.escape(version)}\] - .*\n((?:(?!## \[).*\n?)*)", read(f"{PACKAGE}/CHANGELOG.md"), re.M)
    return entry.group(1).strip() if entry else ""


def version_problems(version):
    if not re.fullmatch(r"\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?", version):
        yield f"Version must look like 1.2.3, got '{version}'."

    places = {
        f"{PACKAGE}/package.json": [json.loads(read(f"{PACKAGE}/package.json"))["version"]],
        f"{PACKAGE}/Runtime/UXCam.cs": re.findall(r'PluginVersion = "([^"]*)"', read(f"{PACKAGE}/Runtime/UXCam.cs")),
        "README.md": re.findall(r"\?path=com\.uxcam\.unity#v([0-9A-Za-z.-]+)", read("README.md")),
    }
    for path, found in places.items():
        if not found or set(found) != {version}:
            yield f"{path} has version {', '.join(sorted(set(found))) or 'none'}, expected {version}."

    if not changelog_entry(version):
        yield f"{PACKAGE}/CHANGELOG.md has no notes for {version}."
    if has_tag("origin", f"v{version}"):
        yield f"v{version} is already released."


def problems(version, sdks):
    checks = (lambda: version_problems(version), sdks.missing_ios, sdks.missing_android)
    for check in checks:
        try:
            yield from check()
        except RuntimeError as error:
            yield f"Could not check {error}"


def summary(version, sdks):
    tag = git("describe", "--tags", "--abbrev=0", "--match", "v[0-9]*").stdout.strip()
    old = NativeSdks(git("show", f"{tag}:{DEPENDENCIES}").stdout) if tag else None
    rows = [
        ("Plugin", tag.removeprefix("v"), version),
        ("UXCam iOS SDK", old and old.ios, sdks.ios),
        ("UXCam Android SDK", old and old.android, sdks.android),
    ]
    lines = ["| | Last release | This release |", "|---|---|---|"]
    lines += [f"| {name} | {before or 'None'} | {now if now == before else f'**{now}**'} |" for name, before, now in rows]
    changed = git("diff", "--name-only", "HEAD").stdout.split()
    if changed:
        lines += ["", "Files changed: " + ", ".join(f"`{path}`" for path in changed)]
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("version")
    parser.add_argument("--summary", type=Path)
    args = parser.parse_args()

    sdks = NativeSdks(read(DEPENDENCIES))
    found = list(problems(args.version, sdks))
    for problem in found:
        print(f"::error::{problem}")
    if found:
        sys.exit(1)

    print(f"v{args.version} is ready to release.")
    if args.summary:
        with args.summary.open("a", encoding="utf-8") as file:
            file.write(summary(args.version, sdks))


if __name__ == "__main__":
    main()
