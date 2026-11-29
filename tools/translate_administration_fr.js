const fs = require('fs');
const path = require('path');

const enPath = path.resolve(__dirname, '..', 'services', 'administration', 'src', 'ResourceryPlatformWorkflow.Administration.Domain.Shared', 'Localization', 'Administration', 'en.json');
const frPath = path.resolve(__dirname, '..', 'services', 'administration', 'src', 'ResourceryPlatformWorkflow.Administration.Domain.Shared', 'Localization', 'Administration', 'fr.json');
const reportPath = path.resolve(__dirname, 'administration_auto_translate_fr_report.json');

const en = JSON.parse(fs.readFileSync(enPath, 'utf8'));
const fr = JSON.parse(fs.readFileSync(frPath, 'utf8'));
const enTexts = en.texts || {};
const frTexts = fr.texts || {};

let needsTranslation = Object.keys(enTexts).filter(key => !frTexts[key] || frTexts[key] === enTexts[key]);
const offset = Number(process.env.TRANSLATE_OFFSET || 0);
const limit = process.env.TRANSLATE_LIMIT ? Number(process.env.TRANSLATE_LIMIT) : needsTranslation.length;
needsTranslation = needsTranslation.slice(offset, offset + limit);
const report = { translated: [], failed: [] };

async function googleTranslate(text) {
  const endpoint = 'https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=fr&dt=t&q=' + encodeURIComponent(text);
  const response = await fetch(endpoint, { headers: { 'User-Agent': 'local-localization-translation/1.0' } });
  if (!response.ok) throw new Error(`Google HTTP ${response.status}`);
  const body = await response.json();
  if (Array.isArray(body) && Array.isArray(body[0])) {
    return body[0].map(segment => segment[0] || '').join('').trim();
  }
  throw new Error('Unexpected Google Translate response');
}

async function libreTranslate(text) {
  for (const endpoint of ['https://libretranslate.com/translate', 'https://translate.astian.org/translate']) {
    try {
      const response = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'User-Agent': 'local-localization-translation/1.0' },
        body: JSON.stringify({ q: text, source: 'en', target: 'fr', format: 'text' })
      });
      if (!response.ok) continue;
      const body = await response.json();
      if (body.translatedText) return body.translatedText.trim();
    } catch (_) { }
  }
  throw new Error('All LibreTranslate endpoints failed');
}

async function translateText(text) {
  try { return await libreTranslate(text); } catch (_) { return await googleTranslate(text); }
}

async function main() {
  console.log(`Translating ${needsTranslation.length} entries from offset ${offset}`);
  for (let i = 0; i < needsTranslation.length; i++) {
    const key = needsTranslation[i];
    const english = enTexts[key];
    try {
      const translated = await translateText(english);
      frTexts[key] = translated;
      report.translated.push({ key, translated });
    } catch (error) {
      console.error(`FAILED ${key}: ${error.message}`);
      report.failed.push({ key, error: error.message });
    }
    if ((i + 1) % 10 === 0) {
      fs.writeFileSync(frPath, JSON.stringify({ culture: 'fr', texts: frTexts }, null, 2) + '\n', 'utf8');
      console.log(`Progress: ${i + 1}/${needsTranslation.length}`);
    }
    await new Promise(resolve => setTimeout(resolve, 300));
  }

  fs.writeFileSync(frPath, JSON.stringify({ culture: 'fr', texts: frTexts }, null, 2) + '\n', 'utf8');
  fs.writeFileSync(reportPath, JSON.stringify(report, null, 2) + '\n', 'utf8');
  console.log(`DONE translated=${report.translated.length} failed=${report.failed.length}`);
}

main().catch(error => {
  console.error(error);
  process.exit(1);
});
