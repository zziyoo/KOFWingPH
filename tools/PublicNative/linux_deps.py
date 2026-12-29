"""Build a private C development sysroot for Debian 13 amd64. No apt install or maintainer scripts."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
import lzma
import os
from pathlib import Path
import platform
import re
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
SNAPSHOT = 'https://snapshot.debian.org/archive/debian/20261117T190000Z'
DIST = SNAPSHOT + '/dists/trixie'
INDEX = 'main/binary-amd64/Packages.xz'
# Verified against the signed Release of Debian 13.7. Never track a mutable suite.
RELEASE_SHA = '0584fba32e13e0ab8285fb16c27adea1ec03a73669c18702821094fd6ca86675'
INDEX_SHA = '7778d3e3f303b7ddb8ce0fe7c8d57473a076c6bf2e8f241f75421d2396352498'
LOCK_SHA = 'a2b652975b2ac28dea3e3e41a926c31a704a27c7366f56a56b1dcd8f1c330709'
ARCH = 'x86_64-linux-gnu'
MODULES = 'sdl2 gl glesv2 gtk+-3.0 libavutil libavformat libavcodec libswscale libavfilter libswresample'.split()
# Includes the private .pc dependencies read by Debian pkgconf during --cflags.
PACKAGES = """
libatk-bridge2.0-dev libatk1.0-dev libatspi2.0-dev libavcodec-dev libavfilter-dev
libavformat-dev libavutil-dev libblkid-dev libbrotli-dev libbz2-dev libcairo2-dev
libcloudproviders-dev libdatrie-dev libdbus-1-dev libdeflate-dev libegl-dev
libepoxy-dev libexpat1-dev libffi-dev libfontconfig-dev libfreetype-dev libfribidi-dev
libgdk-pixbuf-2.0-dev libgio-2.0-dev libgl-dev libgles-dev libgles2 libglx-dev
libgraphite2-dev libgtk-3-dev libharfbuzz-dev libjpeg62-turbo-dev liblerc-dev
liblzma-dev libmount-dev libpango1.0-dev libpcre2-dev libpixman-1-dev libpng-dev
libpostproc-dev libsdl2-dev libselinux1-dev libsepol-dev libsharpyuv-dev
libswresample-dev libswscale-dev libsysprof-capture-4-dev libsystemd-dev libthai-dev
libtiff-dev libwayland-dev libwebp-dev libx11-dev libxau-dev libxcb-render0-dev
libxcb-shm0-dev libxcb1-dev libxcomposite-dev libxcursor-dev libxdamage-dev
libxdmcp-dev libxext-dev libxfixes-dev libxft-dev libxi-dev libxinerama-dev
libxkbcommon-dev libxmp-dev libxmp4 libxrandr-dev libxrender-dev libxtst-dev
libzstd-dev shared-mime-info x11proto-dev zlib1g-dev
""".split()


def download(url, target, expected):
    subprocess.run(['curl', '-q', '-fsSL', '--proto', '=https', '--proto-redir', '=https',
                    '--max-time', '120', '--retry', '2', '-o', target, url], check=True)
    if sha256(target.read_bytes()).hexdigest() != expected:
        raise ValueError('SHA-256 mismatch for ' + target.name)


def locked_packages(work):
    release = work / 'InRelease'
    index = work / 'Packages.xz'
    download(DIST + '/InRelease', release, RELEASE_SHA)
    subprocess.run(['sqv', '--keyring', '/usr/share/keyrings/debian-archive-keyring.gpg',
                    '--output', work/'Release', '--cleartext', release], check=True)
    if f' {INDEX_SHA}  9678380 {INDEX}' not in (work/'Release').read_text().splitlines():
        raise ValueError('Unexpected Debian index')
    download(DIST + '/' + INDEX, index, INDEX_SHA)
    wanted = set(PACKAGES)
    selected = {}
    for block in lzma.decompress(index.read_bytes()).decode().split('\n\n'):
        name = block.partition('\n')[0].removeprefix('Package: ')
        if name not in wanted:
            continue
        row = dict(re.findall(r'^(Version|Filename|SHA256): (.+)$', block, re.M))
        if name in selected or not row['Filename'].startswith('pool/'):
            raise ValueError('Unexpected package record for ' + name)
        selected[name] = row
    if selected.keys() != wanted:
        raise ValueError('Incomplete dependency lock')
    return selected


def flags(dest):
    prefix = dest.resolve() / 'usr'
    lib = prefix / 'lib' / ARCH
    return dict(PKG_CONFIG_SYSROOT_DIR=str(dest.resolve()), PKG_CONFIG_PATH='',
                PKG_CONFIG_LIBDIR=f'{lib}/pkgconfig:{prefix}/share/pkgconfig',
                CGO_ENABLED='1', CGO_CFLAGS=f'-I{prefix}/include -I{prefix}/include/{ARCH}',
                CGO_LDFLAGS=f'-L{lib}', LD_LIBRARY_PATH=str(lib))


def prepare(dest):
    if (platform.system(), platform.machine()) != ('Linux', 'x86_64'):
        raise ValueError('Debian 13 amd64 only')
    if dest.is_relative_to(ROOT) or not re.fullmatch(r'[/A-Za-z0-9_.-]+', str(dest)):
        raise ValueError('Use a simple fresh path outside the repository')
    dest.mkdir(mode=0o700)
    with TemporaryDirectory(dir=dest) as scratch:
        work = Path(scratch)
        packages = locked_packages(work)
        receipt = (json.dumps(packages, indent=2, sort_keys=True) + '\n').encode()
        if sha256(receipt).hexdigest() != LOCK_SHA:
            raise ValueError('Unexpected dependency set')

        def fetch(name):
            row = packages[name]
            path = work / (name + '.deb')
            try:
                download(SNAPSHOT + '/' + row['Filename'], path, row['SHA256'])
            except subprocess.CalledProcessError:
                download('https://deb.debian.org/debian/' + row['Filename'], path, row['SHA256'])
            return path

        # dpkg-deb restores the mode of the package's root directory too.
        # Keep the private parent outside the archive's extraction root.
        unpacked = work / 'root'
        with ThreadPoolExecutor(max_workers=5) as pool:
            for archive in pool.map(fetch, PACKAGES):
                subprocess.run(['dpkg-deb', '-x', archive, unpacked], check=True)
        for child in unpacked.iterdir():
            child.rename(dest / child.name)
    # Debian -dev packages refer to matching runtime objects by relative name.
    # Resolve only exact existing system names. Never write into host libdirs.
    lib = dest / 'usr/lib' / ARCH
    for link in lib.glob('*.so'):
        if link.is_symlink():
            target = link.readlink()
            host = Path('/usr/lib') / ARCH / target
            if target.name == str(target) and host.is_file() and not os.path.lexists(lib / target):
                (lib / target).symlink_to(host)
    env = dict(os.environ, **flags(dest))
    subprocess.run(['pkg-config', '--cflags', '--libs', *MODULES], env=env,
                   check=True, stdout=subprocess.DEVNULL)
    (dest/'packages.json').write_bytes(receipt)
    print(f'Verified and unpacked {len(packages)} Debian packages')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('dest', type=Path)
    args = parser.parse_args()
    os.umask(0o077)
    prepare(args.dest.resolve())
