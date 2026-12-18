"""Black-box tests against the Release build. No network or third-party packages."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

DLL = Path(__file__).resolve().parents[1] / "src/bin/Release/net10.0/SentinelForge.dll"


class CliTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.stage = self.root / "stage"
        self.stage.mkdir()
        self.manifest = self.root / "SHA256SUMS"
        self.file = self.stage / "app.bin"
        self.file.write_bytes(b"abc")

    def cli(self, *args, code=0):
        result = subprocess.run(["dotnet", DLL, *args], timeout=15, capture_output=True)
        self.assertEqual(result.returncode, code, result.stderr)
        self.assertNotIn(str(self.root).encode(), result.stderr)
        if code == 2:
            self.assertEqual(result.stdout, b"")
            self.assertTrue(result.stderr)
        return result.stdout

    def baseline(self):
        self.manifest.write_bytes(self.cli("manifest", self.stage))

    def verify(self, code=0):
        return self.cli("verify", self.stage, self.manifest, code=code)

    def test_known_hash_and_stable_order(self):
        (self.stage / "A.dat").write_bytes(b"")
        self.baseline()
        expected = "".join(f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n"
                           for p in [self.stage / "A.dat", self.file])
        self.assertEqual(self.manifest.read_bytes(), expected.encode())
        self.assertEqual(json.loads(self.verify()), dict(checked=2, passed=True,
                         missing=[], unexpected=[], changed=[]))

    def test_each_mismatch_blocks_release(self):
        self.baseline()
        self.file.write_bytes(b"abd")
        self.assertEqual(json.loads(self.verify(1))["changed"], ["app.bin"])
        self.file.unlink()
        self.assertEqual(json.loads(self.verify(1))["missing"], ["app.bin"])
        self.file.write_bytes(b"abc")
        (self.stage / "extra").touch()
        report = json.loads(self.verify(1))
        self.assertFalse(report["passed"])
        self.assertEqual(report["unexpected"], ["extra"])

    def test_invalid_manifests(self):
        self.baseline()
        valid = self.manifest.read_bytes()
        for data in [b"", b"x" * 1048577, b"\xff", b"short", valid * 2,
                     valid + valid.upper(), b"z" * 64 + b"  app.bin",
                     valid.replace(b"app.bin", b"../outside"),
                     valid.replace(b"app.bin", b"CON.txt")]:
            with self.subTest(size=len(data)):
                self.manifest.write_bytes(data)
                self.verify(2)

    def test_empty_and_nested_stage(self):
        self.file.unlink()
        self.cli("manifest", self.stage, code=2)
        self.file.mkdir()
        self.cli("manifest", self.stage, code=2)

    def test_links(self):
        if os.name == "nt":
            self.skipTest("Link creation requires Windows privileges")
        (self.stage / "alias").symlink_to(self.file)
        self.cli("manifest", self.stage, code=2)

    def test_missing_input_and_usage(self):
        self.verify(2)
        self.cli("verify", code=2)
        self.cli("manifest", self.root / "missing", code=2)
        self.assertIn(b"SHA-256", self.cli("--help"))


if __name__ == "__main__":
    unittest.main(verbosity=2)
