"""Tests for the license scripts of the AppImage build: python3 -m unittest discover build/linux"""
import hashlib, json, os, subprocess, sys, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent


class Notices(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.cache = self.root / "cache"
        self.texts = self.root / "notices" / "linux"
        for name in ("LICENSE.txt", "THIRD-PARTY-NOTICES.txt"):
            self.write(self.cache / "skiasharp.nativeassets.linux" / "4.0.0" / name, "Skia " + name)
        self.write(self.texts / "tmds.dbus.protocol-0.9.0" / "LICENSE", "MIT Tmds")
        self.deps = self.make_deps({"SkiaSharp.NativeAssets.Linux": "4.0.0", "Tmds.DBus.Protocol": "0.9.0"})
        self.notice = self.write(self.root / "NOTICE.txt",
                                 "Windows\nTmds.DBus.Protocol 0.9.0\nLinux-AppImage\n"
                                 "- SkiaSharp.NativeAssets.Linux 4.0.0 \n- Tmds.DBus.Protocol 0.9.0 \n")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, path, text):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return path

    def make_deps(self, packages, extra=None):
        target = {f"{n}/{v}": {"runtime": {}} for n, v in packages.items()}
        target.update(extra or {})
        target["spruce/1.0.0"] = {"runtime": {}}
        libraries = {k: {"type": "project" if k.startswith("spruce") else "package"} for k in target}
        return self.write(self.root / "spruce.deps.json", json.dumps(
            {"runtimeTarget": {"name": "t"}, "targets": {"t": target}, "libraries": libraries}))

    def run_script(self, name, *args):
        return subprocess.run([sys.executable, str(HERE / name), *map(str, args)], capture_output=True, text=True)

    def generate(self):
        return self.run_script("notices.py", self.root / "out.txt", "--deps", self.deps,
                               "--cache", self.cache, "--texts", self.texts)

    def check(self):
        return self.run_script("check_notices.py", self.deps, self.notice, self.root / "out.txt")

    def test_alles_genannt_exit0(self):
        self.assertEqual(0, self.generate().returncode)
        out = (self.root / "out.txt").read_text(encoding="utf-8")
        self.assertIn("Tmds.DBus.Protocol 0.9.0", out)
        self.assertIn("MIT Tmds", out)
        result = self.check()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_fehlendes_paket_exit1_nennt_es(self):
        self.generate()
        self.write(self.notice, "Linux-AppImage\nSkiaSharp.NativeAssets.Linux 4.0.0\n")
        result = self.check()
        self.assertEqual(1, result.returncode)
        self.assertIn("Tmds.DBus.Protocol 0.9.0", result.stdout)

    def test_alte_version_exit1(self):
        self.generate()
        self.write(self.notice, "Linux-AppImage\nSkiaSharp.NativeAssets.Linux 4.0.0\nTmds.DBus.Protocol 0.9.01\n")
        self.assertEqual(1, self.check().returncode)

    def test_startprogramm_fassung_muss_in_notice_stehen(self):
        self.generate()
        args = ("check_notices.py", self.deps, self.notice, self.root / "out.txt", "20260101")
        result = self.run_script(*args)
        self.assertEqual(1, result.returncode)
        self.assertIn("Fassung 20260101", result.stdout)
        self.write(self.notice, self.notice.read_text(encoding="utf-8") + "type2-runtime, Fassung 20260101 \n")
        self.assertEqual(0, self.run_script(*args).returncode)

    def test_paket_ohne_laufzeitdatei_wird_nicht_verlangt(self):
        self.deps = self.make_deps({"Tmds.DBus.Protocol": "0.9.0"}, {"Nur.Zum.Bauen/1.0.0": {}})
        self.assertEqual(0, self.generate().returncode)
        self.assertEqual(0, self.check().returncode)

    def test_fehlende_oder_leere_quelle_bricht_ab(self):
        source = self.cache / "skiasharp.nativeassets.linux" / "4.0.0" / "LICENSE.txt"
        for content in ("  \n", None):
            source.unlink() if content is None else self.write(source, content)
            result = self.generate()
            self.assertEqual(1, result.returncode)
            self.assertIn("LICENSE.txt", result.stderr)
            self.assertFalse((self.root / "out.txt").exists())

    def test_neue_version_ohne_passenden_text_bricht_ab(self):
        self.deps = self.make_deps({"Tmds.DBus.Protocol": "0.9.1"})
        result = self.generate()
        self.assertEqual(1, result.returncode)
        self.assertIn("tmds.dbus.protocol-0.9.1", result.stderr)

    def test_unbekanntes_paket_bricht_ab(self):
        self.deps = self.make_deps({"Neues.Paket": "1.0.0"})
        result = self.generate()
        self.assertEqual(1, result.returncode)
        self.assertIn("Neues.Paket", result.stderr)


class Runtime(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.source = self.root / "runtime-x86_64"
        self.source.write_bytes(b"runtime")
        self.cache = self.root / "cache"

    def tearDown(self):
        self.tmp.cleanup()

    def fetch(self, url, content=b"runtime"):
        env = dict(os.environ, SPRUCE_TEST_RUNTIME_URL=url, SPRUCE_TEST_RUNTIME_SHA256=hashlib.sha256(content).hexdigest())
        return subprocess.run(["bash", str(HERE / "fetch_runtime.sh"), str(self.cache)],
                              capture_output=True, text=True, env=env)

    def test_falsche_pruefsumme_bricht_ab_und_loescht(self):
        result = self.fetch(self.source.as_uri(), content=b"etwas anderes")
        self.assertEqual(1, result.returncode)
        self.assertIn("Prüfsumme", result.stderr)
        self.assertEqual("", result.stdout)
        self.assertEqual([], list(self.cache.iterdir()))

    def test_fremde_umgebung_ersetzt_die_vorgabe_nicht(self):
        env = dict(os.environ, RUNTIME_URL="file:///nirgends", RUNTIME_SHA256="0" * 64, RUNTIME_TAG="0")
        script = f'. "{HERE}/runtime.env"; echo "$RUNTIME_TAG $RUNTIME_URL $RUNTIME_SHA256"'
        out = subprocess.run(["bash", "-c", script], capture_output=True, text=True, env=env).stdout
        self.assertNotIn("nirgends", out)
        self.assertNotIn("0" * 64, out)
        self.assertTrue(out.startswith("2025"), out)

    def test_zwischenspeicher_ohne_netz(self):
        nowhere = (self.root / "fehlt").as_uri()
        first = self.fetch(nowhere)
        self.assertEqual(1, first.returncode)
        self.assertIn("nicht ladbar", first.stderr)
        self.assertEqual(0, self.fetch(self.source.as_uri()).returncode)
        cached = self.fetch(nowhere)
        self.assertEqual(0, cached.returncode, cached.stderr)
        self.assertEqual(b"runtime", Path(cached.stdout.strip()).read_bytes())


if __name__ == "__main__":
    unittest.main()
