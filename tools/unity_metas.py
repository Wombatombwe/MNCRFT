"""Creates missing .meta files with stable ids, so a new asset has the same id on every machine.
Unity fills in the import settings itself. Usage: unity_metas.py"""
import hashlib
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
for base in (ROOT / "Glubina/Assets", ROOT / "unity-packages/com.glubina.core"):
    for folder, folders, files in os.walk(base):
        for name in folders + files:
            path = Path(folder) / name
            meta = path.with_name(name + ".meta")
            if name.endswith(".meta") or name.startswith(".") or meta.exists():
                continue
            guid = hashlib.md5(path.relative_to(ROOT).as_posix().encode()).hexdigest()
            text = f"fileFormatVersion: 2\nguid: {guid}\n"
            if path.is_dir():
                text += "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
            meta.write_text(text, newline="\n")
            print("created", meta.relative_to(ROOT))
