#!/usr/bin/env python3
"""TinyPost 三平台发布打包脚本（WinUI 3 / Avalonia）。

产物（默认输出到 dist-installer/）：
  Windows x64 : TinyPost-<ver>-win-x64-setup.exe（NSIS 安装包）
                TinyPost-<ver>-win-x64-portable.zip（便携包）
  Linux arm64 : tinypost_<ver>_arm64.deb / tinypost-<ver>-1.aarch64.rpm
  Linux x64   : tinypost_<ver>_amd64.deb / tinypost-<ver>-1.x86_64.rpm
  SHA256SUMS.txt

工具要求：
  - Windows 目标：Windows + .NET 8 SDK + NSIS（makensis，可用 MAKENSIS 环境变量或 --makensis 指定）
  - Linux 目标：Linux 上需要 dpkg-deb 与 rpmbuild；在 Windows 上运行时会自动委托已安装
    python3 + dpkg-deb + rpmbuild 的默认 WSL 发行版完成 Linux 打包（发布步骤仍可在 Windows 完成）。
"""

from __future__ import annotations

import argparse
import hashlib
import io
import os
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_OUT = ROOT / "dist-installer"

TARGETS = {
    "win-x64": {
        "platform": "win",
        "project": ROOT / "dotnet/Clients/src/TinyPost.WinUI/TinyPost.WinUI.csproj",
    },
    "linux-arm64": {
        "platform": "linux",
        "project": ROOT / "dotnet/Clients/src/TinyPost.Avalonia/TinyPost.Avalonia.csproj",
        "deb_arch": "arm64",
        "rpm_arch": "aarch64",
    },
    "linux-x64": {
        "platform": "linux",
        "project": ROOT / "dotnet/Clients/src/TinyPost.Avalonia/TinyPost.Avalonia.csproj",
        "deb_arch": "amd64",
        "rpm_arch": "x86_64",
    },
}

MAINTAINER = "xyztony999 <42613048+xyztony999@users.noreply.github.com>"
HOMEPAGE = "https://github.com/xyztony999/TinyPost"
DESKTOP_ENTRY = """[Desktop Entry]
Name=TinyPost
Comment=Lightweight local API client
Exec=/usr/bin/tinypost %U
Terminal=false
Type=Application
Icon=tinypost
StartupWMClass=TinyPost.Avalonia
Categories=Network;Development;
"""
WRAPPER = "#!/bin/sh\nexec /opt/TinyPost/TinyPost.Avalonia \"$@\"\n"


def run(cmd: list[str], **kwargs) -> None:
    print("+", " ".join(str(c) for c in cmd), flush=True)
    subprocess.run([str(c) for c in cmd], cwd=ROOT, check=True, **kwargs)


def read_version(arg: str | None) -> str:
    if arg:
        version = arg.strip()
    else:
        # 唯一版本源：dotnet/Directory.Build.props 的 <Version>
        props = (ROOT / "dotnet" / "Directory.Build.props").read_text(encoding="utf-8")
        match = re.search(r"<Version>\s*([^<]+?)\s*</Version>", props)
        version = match.group(1) if match else "0.0.0"
    version = version.lstrip("vV")
    version = re.sub(r"[^0-9A-Za-z._-]", "", version)
    if not version:
        raise SystemExit("版本号为空或非法")
    return version


def verify() -> None:
    run(["dotnet", "build", "dotnet/Core/TinyPost.Core.sln", "--nologo"])
    run(["dotnet", "test", "dotnet/Core/TinyPost.Core.sln", "--nologo", "--no-build"])
    run(["dotnet", "build", "dotnet/Clients/TinyPost.Clients.sln", "--nologo"])
    run(["dotnet", "test", "dotnet/Clients/TinyPost.Clients.sln", "--nologo", "--no-build"])


def publish(target: str, out_root: Path, version: str) -> Path:
    spec = TARGETS[target]
    out_dir = out_root / target
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True)
    project = spec["project"].relative_to(ROOT).as_posix()
    run([
        "dotnet", "publish", project,
        "-c", "Release", "-r", target, "--self-contained", "true",
        "-p", f"Version={version}",
        "-o", out_dir.as_posix(), "--nologo",
    ])
    shutil.copy2(ROOT / "LICENSE", out_dir / "LICENSE")
    return out_dir


# ---------- Windows：便携 zip + NSIS setup exe ----------

def make_zip(src_dir: Path, out_file: Path) -> None:
    with zipfile.ZipFile(out_file, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for path in sorted(src_dir.rglob("*")):
            if path.is_file():
                zf.write(path, f"TinyPost/{path.relative_to(src_dir).as_posix()}")


def find_makensis(explicit: str | None) -> Path:
    candidates: list[Path] = []
    if explicit:
        candidates.append(Path(explicit))
    env = os.environ.get("MAKENSIS")
    if env:
        candidates.append(Path(env))
    found = shutil.which("makensis")
    if found:
        candidates.append(Path(found))
    for base in (os.environ.get("ProgramFiles(x86)"), os.environ.get("ProgramFiles")):
        if base:
            candidates.append(Path(base) / "NSIS" / "makensis.exe")
    candidates.append(Path("C:/ProgramData/chocolatey/bin/makensis.exe"))
    for candidate in candidates:
        if candidate and candidate.is_file():
            return candidate
    raise SystemExit(
        "未找到 NSIS 的 makensis.exe：请安装 NSIS 3（https://nsis.sourceforge.io/）"
        "，或设置环境变量 MAKENSIS / 传 --makensis <路径>"
    )


def make_setup_exe(src_dir: Path, out_file: Path, version: str, makensis: Path) -> None:
    nsi = ROOT / "scripts" / "tinypost.nsi"
    icon = ROOT / "brand" / "tinypost.ico"
    cmd = [
        str(makensis),
        f"/DVERSION={version}",
        f"/DSOURCE_DIR={src_dir}",
        f"/DOUTFILE={out_file}",
    ]
    if icon.exists():
        cmd.append(f"/DICON={icon}")
    cmd.append(str(nsi))
    run(cmd)
    if not out_file.exists():
        raise RuntimeError(f"NSIS 未生成安装包：{out_file}")


# ---------- Linux：deb + rpm（原生工具） ----------

def is_linux_executable(path: Path) -> bool:
    name = path.name
    return name in ("TinyPost.Avalonia", "createdump") or ".so" in name


def write_file(path: Path, data: bytes, mode: int) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    os.chmod(path, mode)


def ensure_dir(path: Path) -> None:
    path.mkdir(parents=True, exist_ok=True)
    os.chmod(path, 0o755)


def populate_linux_root(src_dir: Path, root: Path) -> int:
    """把发布目录装配成 Linux 包根：opt/TinyPost + usr/bin/tinypost + desktop/icon/copyright。返回文件总字节数。"""
    total_bytes = 0
    opt = root / "opt" / "TinyPost"
    for path in sorted(src_dir.rglob("*")):
        rel = path.relative_to(src_dir)
        target = opt / rel
        if path.is_dir():
            ensure_dir(target)
        else:
            data = path.read_bytes()
            total_bytes += len(data)
            write_file(target, data, 0o755 if is_linux_executable(path) else 0o644)
    for directory in (root / "opt", root / "usr", root / "usr" / "bin"):
        ensure_dir(directory)

    wrapper = WRAPPER.encode("utf-8")
    total_bytes += len(wrapper)
    write_file(root / "usr" / "bin" / "tinypost", wrapper, 0o755)

    desktop = DESKTOP_ENTRY.encode("utf-8")
    total_bytes += len(desktop)
    write_file(root / "usr" / "share" / "applications" / "tinypost.desktop", desktop, 0o644)

    icon = ROOT / "brand" / "icon-512.png"
    if not icon.exists():
        icon = ROOT / "resources" / "icon.png"
    if icon.exists():
        icon_data = icon.read_bytes()
        total_bytes += len(icon_data)
        write_file(root / "usr" / "share" / "icons" / "hicolor" / "512x512" / "apps" / "tinypost.png", icon_data, 0o644)

    license_data = (ROOT / "LICENSE").read_bytes()
    total_bytes += len(license_data)
    write_file(root / "usr" / "share" / "doc" / "tinypost" / "copyright", license_data, 0o644)
    return total_bytes


def make_deb(src_dir: Path, out_file: Path, version: str, deb_arch: str) -> None:
    dpkg = shutil.which("dpkg-deb")
    if not dpkg:
        raise SystemExit("未找到 dpkg-deb：请在 Linux（或带 dpkg-deb 的 WSL）运行 Linux 目标打包")
    with tempfile.TemporaryDirectory(prefix="tinypost-deb-") as tmp:
        stage = Path(tmp) / "stage"
        ensure_dir(stage)
        total_bytes = populate_linux_root(src_dir, stage)
        control = (
            f"Package: tinypost\n"
            f"Version: {version}\n"
            f"Section: net\n"
            f"Priority: optional\n"
            f"Architecture: {deb_arch}\n"
            f"Maintainer: {MAINTAINER}\n"
            f"Installed-Size: {max(1, total_bytes // 1024)}\n"
            f"Depends: libx11-6, libice6, libsm6, libxext6, libxrandr2, libxi6, libxcursor1, "
            f"libfontconfig1, libfreetype6, libglib2.0-0 | libglib2.0-0t64, "
            f"libssl3 | libssl1.1, libicu72 | libicu70 | libicu67 | libicu\n"
            f"Homepage: {HOMEPAGE}\n"
            f"Description: TinyPost - lightweight local API client\n"
            f" Offline-first API client for intranet / Kylin desktop environments.\n"
            f" Data stays in local SQLite. No cloud sync required.\n"
        ).encode("utf-8")
        write_file(stage / "DEBIAN" / "control", control, 0o644)
        ensure_dir(stage / "DEBIAN")
        os.chmod(stage / "DEBIAN" / "control", 0o644)
        run([dpkg, "--root-owner-group", "--build", str(stage), str(out_file)])


def add_tree_to_tar(tf: tarfile.TarFile, root: Path, arcbase: str) -> None:
    now = int(time.time())
    dirs: list[Path] = [root] + sorted(p for p in root.rglob("*") if p.is_dir())
    for directory in dirs:
        rel = directory.relative_to(root).as_posix()
        arc = arcbase if rel == "." else f"{arcbase}/{rel}"
        info = tarfile.TarInfo(arc)
        info.type = tarfile.DIRTYPE
        info.mode = 0o755
        info.mtime = now
        info.uid = info.gid = 0
        info.uname = info.gname = "root"
        tf.addfile(info)
    for path in sorted(root.rglob("*")):
        if not path.is_file():
            continue
        mode = path.stat().st_mode & 0o777
        info = tarfile.TarInfo(f"{arcbase}/{path.relative_to(root).as_posix()}")
        info.mode = mode
        info.mtime = now
        info.uid = info.gid = 0
        info.uname = info.gname = "root"
        info.size = path.stat().st_size
        with open(path, "rb") as f:
            tf.addfile(info, f)


def make_rpm(src_dir: Path, out_file: Path, version: str, rpm_arch: str) -> None:
    rpmbuild = shutil.which("rpmbuild")
    if not rpmbuild:
        raise SystemExit("未找到 rpmbuild：请在已安装 rpmbuild 的 Linux/WSL 运行 Linux 目标打包")
    with tempfile.TemporaryDirectory(prefix="tinypost-rpm-") as tmp:
        tmp_path = Path(tmp)
        topdir = tmp_path / "rpmbuild"
        for sub in ("BUILD", "RPMS", "SOURCES", "SPECS", "SRPMS"):
            ensure_dir(topdir / sub)
        src_root = tmp_path / f"tinypost-{version}"
        ensure_dir(src_root)
        populate_linux_root(src_dir, src_root)
        tar_path = topdir / "SOURCES" / f"tinypost-{version}.tar.gz"
        with tarfile.open(tar_path, "w:gz", compresslevel=6) as tf:
            add_tree_to_tar(tf, src_root, f"tinypost-{version}")
        spec = f"""%global debug_package %{{nil}}
%global __os_install_post %{{nil}}
%global _build_id_links none

Name: tinypost
Version: {version}
Release: 1
Summary: Lightweight local API client
License: MIT
URL: {HOMEPAGE}
Source0: tinypost-{version}.tar.gz
AutoReqProv: no
Requires: libX11, libICE, libSM, libXext, libXrandr, libXi, libXcursor, fontconfig, freetype, glib2, openssl, libicu

%description
TinyPost is an offline-first local API client for intranet / Kylin desktop environments.
Data stays in local SQLite. No cloud sync required.

%prep
%setup -q

%build

%install
rm -rf %{{buildroot}}
mkdir -p %{{buildroot}}
cp -a opt %{{buildroot}}/opt
cp -a usr %{{buildroot}}/usr

%files
/opt/TinyPost
/usr/bin/tinypost
/usr/share/applications/tinypost.desktop
/usr/share/icons/hicolor/512x512/apps/tinypost.png
/usr/share/doc/tinypost/copyright
"""
        spec_path = topdir / "SPECS" / "tinypost.spec"
        spec_path.write_text(spec, encoding="utf-8")
        run([rpmbuild, "-bb", "--target", rpm_arch, "--define", f"_topdir {topdir}", str(spec_path)])
        built_dir = topdir / "RPMS" / rpm_arch
        built = built_dir / f"tinypost-{version}-1.{rpm_arch}.rpm"
        if not built.exists():
            matches = list((topdir / "RPMS").rglob("*.rpm"))
            if not matches:
                raise RuntimeError(f"rpmbuild 未产出 RPM：{out_file}")
            built = matches[0]
        shutil.copy2(built, out_file)


# ---------- Windows -> WSL 委托（Linux 打包） ----------

def wsl_ready() -> bool:
    try:
        probe = subprocess.run(
            ["wsl.exe", "bash", "-lc", "command -v python3 >/dev/null && command -v dpkg-deb >/dev/null && command -v rpmbuild >/dev/null"],
            capture_output=True, text=True, timeout=30,
        )
        return probe.returncode == 0
    except Exception:
        return False


def to_wsl_path(path: Path) -> str:
    posix = path.resolve().as_posix()
    match = re.match(r"^([A-Za-z]):/(.*)$", posix)
    if match:
        return f"/mnt/{match.group(1).lower()}/{match.group(2)}"
    return posix


def package_linux_via_wsl(version: str, targets: list[str], out_root: Path) -> None:
    if not wsl_ready():
        raise SystemExit(
            "Linux 目标需要 dpkg-deb 与 rpmbuild：请在已安装它们的 Linux/WSL 环境运行打包；"
            "Windows 目标不受影响（--targets win-x64）"
        )
    script_rel = Path(__file__).resolve().relative_to(ROOT).as_posix()
    command = (
        f"cd '{to_wsl_path(ROOT)}' && python3 '{script_rel}' --version '{version}' "
        f"--targets '{','.join(targets)}' --output '{to_wsl_path(out_root)}' "
        f"--skip-verify --skip-publish --no-wsl"
    )
    run(["wsl.exe", "bash", "-lc", command])


# ---------- 产物清单与校验 ----------

def expected_artifacts(version: str, targets: list[str], out_root: Path) -> list[Path]:
    result: list[Path] = []
    for target in targets:
        if target == "win-x64":
            result.append(out_root / f"TinyPost-{version}-win-x64-portable.zip")
            result.append(out_root / f"TinyPost-{version}-win-x64-setup.exe")
        elif target == "linux-arm64":
            result.append(out_root / f"tinypost_{version}_arm64.deb")
            result.append(out_root / f"tinypost-{version}-1.aarch64.rpm")
        elif target == "linux-x64":
            result.append(out_root / f"tinypost_{version}_amd64.deb")
            result.append(out_root / f"tinypost-{version}-1.x86_64.rpm")
    return result


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def write_checksums(version: str, targets: list[str], out_root: Path) -> None:
    artifacts = expected_artifacts(version, targets, out_root)
    missing = [str(p) for p in artifacts if not p.exists()]
    if missing:
        raise RuntimeError("缺少预期发布产物：" + "、".join(missing))
    lines = []
    for artifact in artifacts:
        digest = sha256_file(artifact)
        lines.append(f"{digest}  {artifact.name}")
        print(f"  {artifact.name}  {artifact.stat().st_size / (1024 * 1024):.1f} MiB  sha256={digest[:16]}…")
    (out_root / "SHA256SUMS.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"产物：{len(artifacts)} 个，校验清单：{out_root / 'SHA256SUMS.txt'}")


def main() -> int:
    # Windows CI 控制台默认代码页（cp1252）无法编码中文输出，统一改为 UTF-8
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description="TinyPost 三平台发布打包（setup exe/zip + deb/rpm）")
    parser.add_argument("--version", help="版本号（默认读取 dotnet/Directory.Build.props）")
    parser.add_argument("--output", default=str(DEFAULT_OUT), help="产物输出目录")
    parser.add_argument("--targets", "--rids", dest="targets", default="win-x64,linux-arm64,linux-x64",
                        help="要构建的目标，逗号分隔：win-x64,linux-arm64,linux-x64")
    parser.add_argument("--skip-verify", action="store_true", help="跳过 Core/Clients 构建与测试门禁")
    parser.add_argument("--skip-publish", action="store_true", help="复用已有 publish 目录（跳过 dotnet publish）")
    parser.add_argument("--makensis", help="makensis.exe 路径（默认取 MAKENSIS 环境变量/常见路径）")
    parser.add_argument("--no-wsl", action="store_true", help="内部使用：禁止 Windows 向 WSL 委托 Linux 打包")
    args = parser.parse_args()

    version = read_version(args.version)
    out_root = Path(args.output)
    if not out_root.is_absolute():
        out_root = ROOT / out_root
    out_root.mkdir(parents=True, exist_ok=True)
    targets = [t.strip() for t in args.targets.split(",") if t.strip()]
    for target in targets:
        if target not in TARGETS:
            raise SystemExit(f"不支持的目标：{target}（可选：{', '.join(TARGETS)}）")

    if not args.skip_verify:
        verify()

    win_targets = [t for t in targets if TARGETS[t]["platform"] == "win"]
    linux_targets = [t for t in targets if TARGETS[t]["platform"] == "linux"]

    if os.name == "nt":
        if win_targets:
            if not args.skip_publish:
                for target in win_targets:
                    publish(target, out_root, version)
            for target in win_targets:
                src_dir = out_root / target
                if not src_dir.is_dir():
                    raise SystemExit(f"缺少发布目录：{src_dir}（请去掉 --skip-publish）")
                make_zip(src_dir, out_root / f"TinyPost-{version}-{target}-portable.zip")
                makensis = find_makensis(args.makensis)
                make_setup_exe(src_dir, out_root / f"TinyPost-{version}-{target}-setup.exe", version, makensis)
        if linux_targets:
            if not args.skip_publish:
                for target in linux_targets:
                    publish(target, out_root, version)
            if args.no_wsl:
                raise SystemExit("Windows 本机无法直接构建 Linux 包（需要 dpkg-deb/rpmbuild）；请在 Linux/WSL 上运行 Linux 目标")
            package_linux_via_wsl(version, linux_targets, out_root)
    else:
        if win_targets:
            raise SystemExit("Windows 目标（setup exe / zip）需在 Windows 上打包")
        if not args.skip_publish:
            for target in linux_targets:
                publish(target, out_root, version)
        for target in linux_targets:
            src_dir = out_root / target
            if not src_dir.is_dir():
                raise SystemExit(f"缺少发布目录：{src_dir}（请去掉 --skip-publish）")
            spec = TARGETS[target]
            make_deb(src_dir, out_root / f"tinypost_{version}_{spec['deb_arch']}.deb", version, spec["deb_arch"])
            make_rpm(src_dir, out_root / f"tinypost-{version}-1.{spec['rpm_arch']}.rpm", version, spec["rpm_arch"])

    write_checksums(version, targets, out_root)
    return 0


if __name__ == "__main__":
    sys.exit(main())
