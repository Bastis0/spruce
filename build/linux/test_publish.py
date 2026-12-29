import os
import re
import unittest

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")


def read(*parts):
    with open(os.path.join(ROOT, *parts), encoding="utf-8-sig") as file:
        return file.read()


class WindowsNoticeCheck(unittest.TestCase):
    """publish.ps1 cannot run here (no PowerShell), so this pins which text its NOTICE checks look at."""

    def test_linux_block_cannot_satisfy_the_windows_check(self):
        script = read("build", "publish.ps1")
        cut = re.search(r"^\$windowsNotice = \(\$notice -split '([^']+)'\)\[0\]", script, re.M)
        self.assertIsNotNone(cut, "publish.ps1 does not cut NOTICE.txt before the Linux block")
        windows = read("NOTICE.txt").split(cut[1])[0]
        self.assertIn("Windows-Programm (Spruce.exe)", windows)
        self.assertIn("SkiaSharp ", windows)
        self.assertIn("Microsoft .NET ", windows)
        self.assertNotIn("Avalonia 12", windows.split("Windows-Programm (Spruce.exe)")[1])
        checks = re.findall(r"\$(\w+)\.Contains\(\"(?:SkiaSharp|Microsoft \.NET) \$", script)
        self.assertEqual(["windowsNotice", "windowsNotice"], checks)


if __name__ == "__main__":
    unittest.main()
