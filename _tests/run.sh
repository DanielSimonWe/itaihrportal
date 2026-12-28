#!/usr/bin/env bash
# Ein Lauf für die ganze Suite. Schreibt das Protokoll nach var/test/protokoll.md
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/var/test"
mkdir -p "$OUT"
STAMP="$(date '+%Y-%m-%d %H:%M')"
LOG="$OUT/lauf.log"
TRX="$OUT/tests.trx"
PROTO="$OUT/protokoll.md"
: > "$LOG"

step() { printf '\n== %s ==\n' "$1" | tee -a "$LOG"; }
fail=0
build_ok=1
note() { printf '%s\n' "$1" | tee -a "$LOG"; }

step "Backend und Worker bauen"
if ! dotnet build "$ROOT/_src/backend/Itaihr.slnx" --nologo -v q >>"$LOG" 2>&1; then
  note "Build fehlgeschlagen."
  fail=1
  build_ok=0
else
  note "Build in Ordnung."
fi

step "JavaScript prüfen"
js_ok=0
js_bad=0
if command -v node >/dev/null 2>&1; then
  while IFS= read -r file; do
    if node --check "$file" >>"$LOG" 2>&1; then
      js_ok=$((js_ok + 1))
    else
      js_bad=$((js_bad + 1))
      note "Syntaxfehler: ${file#$ROOT/}"
      fail=1
    fi
  done < <(find "$ROOT/_src/frontend" -name '*.js' -not -path '*/node_modules/*' | sort)
  note "JavaScript: $js_ok Dateien in Ordnung, $js_bad mit Fehler."
else
  note "Node fehlt. JavaScript wurde nicht geprüft."
  fail=1
fi

step "Tests"
rm -f "$TRX"
if [[ "$build_ok" -eq 1 ]]; then
  if ! dotnet test "$ROOT/_tests/Itaihr.Tests/Itaihr.Tests.csproj" --nologo --no-restore --logger "trx;LogFileName=$TRX" --results-directory "$OUT" >>"$LOG" 2>&1; then
    fail=1
  fi
else
  note "Tests wurden nicht gestartet, weil der Build fehlgeschlagen ist."
  fail=1
fi

python3 - "$TRX" "$PROTO" "$STAMP" "$js_ok" "$js_bad" "$fail" "$build_ok" <<'PY'
import sys, xml.etree.ElementTree as ET
from pathlib import Path
trx, proto, stamp, js_ok, js_bad, fail, build_ok = sys.argv[1:]
rows = []
passed = failed = skipped = 0
path = Path(trx)
if path.exists():
    root = ET.parse(path).getroot()
    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
    for item in root.findall(".//t:UnitTestResult", ns):
        name = item.get("testName") or ""
        outcome = item.get("outcome") or ""
        msg = ""
        err = item.find(".//t:Message", ns)
        if err is not None and err.text:
            msg = " ".join(err.text.split())
        rows.append((outcome, name, msg))
        if outcome == "Passed":
            passed += 1
        elif outcome == "NotExecuted":
            skipped += 1
        else:
            failed += 1
elif build_ok == "1":
    failed = 1
    rows.append(("Failed", "Testlauf", "Es wurde keine Ergebnisdatei geschrieben."))

ok = fail == "0" and failed == 0 and int(js_bad) == 0 and build_ok == "1"
lines = [
    "# Testprotokoll",
    "",
    f"Zeit: {stamp}",
    f"Ergebnis: {'bestanden' if ok else 'nicht bestanden'}",
    "",
    f"- Build: {'in Ordnung' if build_ok == '1' else 'fehlgeschlagen'}",
    f"- Tests bestanden: {passed}",
    f"- Tests fehlgeschlagen: {failed}",
    f"- Tests übersprungen: {skipped}",
    f"- JavaScript geprüft: {js_ok} in Ordnung, {js_bad} mit Fehler",
    "",
    "## Nicht in diesem Lauf",
    "",
    "- Keine echten Zahlungen, keine Stripe- oder PayPal-Aufrufe",
    "- Kein Aufruf von OpenAI",
    "- Keine Suchläufe gegen fremde Karriereseiten",
    "- Keine Klicks im Browser",
    "- Keine Produktionsdatenbank",
    "",
    "## Einzelne Tests",
    "",
]
for outcome, name, msg in rows:
    mark = "bestanden" if outcome == "Passed" else "fehlgeschlagen" if outcome != "NotExecuted" else "übersprungen"
    lines.append(f"- {mark}: {name}")
    if msg and outcome != "Passed":
        lines.append(f"  - {msg}")
Path(proto).write_text("\n".join(lines) + "\n", encoding="utf-8")
print(f"Protokoll: {proto}")
print(f"{passed} bestanden, {failed} fehlgeschlagen, {skipped} übersprungen")
sys.exit(0 if ok else 1)
PY
