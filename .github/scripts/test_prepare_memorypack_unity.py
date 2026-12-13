#!/usr/bin/env python3
"""Tests for prepare_memorypack_unity.py (#88). Run: python3 .github/scripts/test_prepare_memorypack_unity.py"""
import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import prepare_memorypack_unity as pm  # noqa: E402

PROPS = """<Project>
  <ItemGroup>
    <PackageVersion Include="MemoryPack" Version="1.22.0" />
  </ItemGroup>
</Project>
"""

LOCK = {
    "version": 2,
    "dependencies": {
        ".NETStandard,Version=v2.1": {
            "MemoryPack": {"resolved": "1.22.0", "contentHash": "hash-mp"},
            "MemoryPack.Core": {"resolved": "1.22.0", "contentHash": "hash-core"},
            "MemoryPack.Generator": {"resolved": "1.22.0", "contentHash": "hash-gen"},
            "System.Collections.Immutable": {"resolved": "6.0.0", "contentHash": "hash-sci"},
        }
    },
}

MANIFEST = {"dependencies": {"com.cysharp.memorypack": "1.22.0"}}


class PrepareMemoryPackUnityTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.root = self.dir.name
        self.nuget = os.path.join(self.root, "nuget")
        self.write(pm.PACKAGES_PROPS, PROPS)
        self.write(pm.LOCK_FILE, json.dumps(LOCK))
        self.write(os.path.join(pm.PROJECT, pm.MANIFEST_REL), json.dumps(MANIFEST))
        self.seed_package("MemoryPack.Core", "1.22.0", "hash-core", "lib/netstandard2.1/MemoryPack.Core.dll", b"CORE")
        self.seed_package("MemoryPack.Generator", "1.22.0", "hash-gen", "analyzers/dotnet/cs/MemoryPack.Generator.dll", b"GEN")
        self.seed_package("System.Collections.Immutable", "6.0.0", "hash-sci", "lib/netstandard2.0/System.Collections.Immutable.dll", b"SCI")

    def tearDown(self):
        self.dir.cleanup()

    def write(self, rel, text):
        path = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)

    def seed_package(self, pkg_id, version, content_hash, rel_asset, content):
        folder = os.path.join(self.nuget, pkg_id.lower(), version.lower())
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, ".nupkg.metadata"), "w", encoding="utf-8") as f:
            json.dump({"contentHash": content_hash}, f)
        asset_path = os.path.join(folder, *rel_asset.split("/"))
        os.makedirs(os.path.dirname(asset_path), exist_ok=True)
        with open(asset_path, "wb") as f:
            f.write(content)

    def test_prepare_stages_dlls_and_metas_and_clean_removes_them(self):
        notes = pm.prepare(self.root, pm.PROJECT, self.nuget)
        self.assertEqual(len(notes), 3)
        mp_dir = os.path.join(self.root, pm.PROJECT, "Assets", "Plugins", "MemoryPack")
        with open(os.path.join(mp_dir, "MemoryPack.Core.dll"), "rb") as f:
            self.assertEqual(f.read(), b"CORE")
        with open(os.path.join(mp_dir, "System.Collections.Immutable.dll"), "rb") as f:
            self.assertEqual(f.read(), b"SCI")
        with open(os.path.join(mp_dir, "MemoryPack.Generator.dll"), "rb") as f:
            self.assertEqual(f.read(), b"GEN")
        with open(os.path.join(mp_dir, "MemoryPack.Generator.dll.meta"), encoding="utf-8") as f:
            gen_meta = f.read()
        self.assertIn("- RoslynAnalyzer", gen_meta)
        self.assertIn("Exclude Editor: 1", gen_meta)
        with open(os.path.join(mp_dir, "MemoryPack.Core.dll.meta"), encoding="utf-8") as f:
            core_meta = f.read()
        self.assertIn("validateReferences: 0", core_meta)
        self.assertNotIn("RoslynAnalyzer", core_meta)

        pm.clean(self.root, pm.PROJECT)
        self.assertFalse(os.path.exists(os.path.join(self.root, pm.PROJECT, "Assets", "Plugins")))

    def test_content_hash_mismatch_fails(self):
        self.seed_package("MemoryPack.Core", "1.22.0", "wrong-hash", "lib/netstandard2.1/MemoryPack.Core.dll", b"CORE")
        with self.assertRaises(pm.Problem) as ctx:
            pm.prepare(self.root, pm.PROJECT, self.nuget)
        self.assertIn("contentHash", str(ctx.exception))

    def test_manifest_version_mismatch_fails(self):
        self.write(os.path.join(pm.PROJECT, pm.MANIFEST_REL), json.dumps({"dependencies": {"com.cysharp.memorypack": "1.21.4"}}))
        with self.assertRaises(pm.Problem) as ctx:
            pm.prepare(self.root, pm.PROJECT, self.nuget)
        self.assertIn("com.cysharp.memorypack", str(ctx.exception))


if __name__ == "__main__":
    unittest.main()
