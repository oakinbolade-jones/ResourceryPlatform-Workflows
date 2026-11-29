import json
from pathlib import Path

import argostranslate.package
import argostranslate.translate

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "services" / "administration" / "src" / "ResourceryPlatformWorkflow.Administration.Domain.Shared" / "Localization" / "Administration"
EN_PATH = BASE / "en.json"
FR_PATH = BASE / "fr.json"
REPORT_PATH = ROOT / "tools" / "administration_auto_translate_fr_report.json"

with EN_PATH.open("r", encoding="utf-8-sig") as file:
    english = json.load(file).get("texts", {})
with FR_PATH.open("r", encoding="utf-8-sig") as file:
    fr_document = json.load(file)

fr_texts = fr_document.setdefault("texts", {})
argostranslate.package.update_package_index()
installed = argostranslate.package.get_installed_packages()
package = next((p for p in installed if p.from_code == "en" and p.to_code == "fr"), None)

if package is None:
    available = argostranslate.package.get_available_packages()
    package = next(p for p in available if p.from_code == "en" and p.to_code == "fr")
    download_path = package.download()
    argostranslate.package.install_from_path(download_path)

keys = [key for key, text in english.items() if not fr_texts.get(key) or fr_texts[key] == text]
report = {"translated": [], "failed": []}
print(f"Translating {len(keys)} entries offline")

for index, key in enumerate(keys, start=1):
    source = english[key]
    try:
        translated = argostranslate.translate.translate(source, "en", "fr").strip()
        if translated:
            fr_texts[key] = translated
            report["translated"].append({"key": key, "translated": translated})
    except Exception as error:
        report["failed"].append({"key": key, "error": str(error)})

    if index % 25 == 0:
        FR_PATH.write_text(json.dumps(fr_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
        print(f"Progress: {index}/{len(keys)}")

FR_PATH.write_text(json.dumps(fr_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
REPORT_PATH.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(f"DONE translated={len(report['translated'])} failed={len(report['failed'])}")
