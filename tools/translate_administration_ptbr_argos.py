import json
from pathlib import Path

import argostranslate.package
import argostranslate.translate

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "services" / "administration" / "src" / "ResourceryPlatformWorkflow.Administration.Domain.Shared" / "Localization" / "Administration"
EN_PATH = BASE / "en.json"
PT_PATH = BASE / "pt-BR.json"
REPORT_PATH = ROOT / "tools" / "administration_auto_translate_ptbr_report.json"

with EN_PATH.open("r", encoding="utf-8-sig") as file:
    english = json.load(file).get("texts", {})
with PT_PATH.open("r", encoding="utf-8-sig") as file:
    pt_document = json.load(file)

pt_texts = pt_document.setdefault("texts", {})
argostranslate.package.update_package_index()
installed = argostranslate.package.get_installed_packages()
package = next((p for p in installed if p.from_code == "en" and p.to_code == "pt"), None)

if package is None:
    available = argostranslate.package.get_available_packages()
    package = next(p for p in available if p.from_code == "en" and p.to_code == "pt")
    argostranslate.package.install_from_path(package.download())

keys = [key for key, text in english.items() if not pt_texts.get(key) or pt_texts[key] == text]
report = {"translated": [], "failed": []}
print(f"Translating {len(keys)} entries offline")

for index, key in enumerate(keys, start=1):
    source = english[key]
    try:
        translated = argostranslate.translate.translate(source, "en", "pt").strip()
        if translated:
            pt_texts[key] = translated
            report["translated"].append({"key": key, "translated": translated})
    except Exception as error:
        report["failed"].append({"key": key, "error": str(error)})

    if index % 25 == 0:
        PT_PATH.write_text(json.dumps(pt_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
        print(f"Progress: {index}/{len(keys)}")

PT_PATH.write_text(json.dumps(pt_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
REPORT_PATH.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(f"DONE translated={len(report['translated'])} failed={len(report['failed'])}")
