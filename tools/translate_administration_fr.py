import json
import time
from pathlib import Path

from deep_translator import GoogleTranslator, exceptions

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
keys = [key for key, text in english.items() if not fr_texts.get(key) or fr_texts[key] == text]
report = {"translated": [], "failed": []}

translator = GoogleTranslator(source="en", target="fr")
print(f"Translating {len(keys)} entries")

for index, key in enumerate(keys, start=1):
    source = english[key]
    translated = None

    for attempt in range(1, 5):
        try:
            translated = translator.translate(source)
            break
        except exceptions.TooManyRequests as error:
            time.sleep(5 * attempt)
        except Exception as error:
            report["failed"].append({"key": key, "error": str(error)})
            break

    if translated is not None:
        fr_texts[key] = translated.strip() if translated else source
        report["translated"].append({"key": key, "translated": fr_texts[key]})

    if index % 25 == 0:
        FR_PATH.write_text(json.dumps(fr_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
        print(f"Progress: {index}/{len(keys)}")

    time.sleep(0.12)

FR_PATH.write_text(json.dumps(fr_document, ensure_ascii=False, indent=4) + "\n", encoding="utf-8")
REPORT_PATH.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(f"DONE translated={len(report['translated'])} failed={len(report['failed'])}")
