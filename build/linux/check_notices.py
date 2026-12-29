#!/usr/bin/env python3
"""check_notices.py spruce.deps.json NOTICE.txt THIRD-PARTY-NOTICES-Linux.txt: every shipped library is named."""
import re, sys
from shipped import shipped

DOTNET = "Microsoft.NETCore.App.Runtime.linux-x64"


def named(text, entry):
    return re.search(rf"(?<![\w.]){re.escape(entry)}(?![\w.]*\w)", text) is not None


def main():
    deps, notice_path, third_path = sys.argv[1:4]
    notice = open(notice_path, encoding="utf-8-sig").read()
    linux = notice.partition("Linux-AppImage")[2]  # the Windows block must not satisfy the Linux check
    third = open(third_path, encoding="utf-8").read()

    missing = []
    for name, version in shipped(deps):
        if not named(third, f"{name} {version}"):
            missing.append(f"{third_path}: {name} {version}")
        if name == DOTNET:
            entry = f"Microsoft .NET {version}"
        elif name.startswith("Avalonia."):
            entry = f"Avalonia {version}"
        else:
            entry = f"{name} {version}"
        if not named(linux, entry):
            missing.append(f"{notice_path} (Linux-AppImage): {entry}")

    for line in sorted(set(missing)):
        print("Nicht genannt – " + line)
    sys.exit(1 if missing else 0)


if __name__ == "__main__":
    main()
