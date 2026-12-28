#!/usr/bin/env python3
"""ITAIHR Backend – Anbieter-Konten, Bestellungen, Bezahlsystem, Rechnungen, Webhooks, Verwaltung.
Start: python server.py  (Port 8002). API-Dokumentation: /docs (OpenAPI)."""
import csv, datetime as dt, os, hashlib, io, json, re, secrets, sqlite3, threading
from fastapi import FastAPI, Request, Header
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse, Response, StreamingResponse
import config as C, payments as P, invoice as INV

app = FastAPI(title="ITAIHR API", version="1.0", description="Anbieter-Konten, Bestellungen und Bezahlsystem (Rechnung, Überweisung, SEPA-Lastschrift, Kreditkarte, PayPal, Apple Pay, Google Pay, Klarna).")
app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"])

db = sqlite3.connect(C.DB_PATH, check_same_thread=False); db.row_factory = sqlite3.Row
LOCK = threading.Lock()
db.executescript("""
CREATE TABLE IF NOT EXISTS providers(id INTEGER PRIMARY KEY, created TEXT, email TEXT UNIQUE, pw TEXT, company TEXT, contact TEXT, phone TEXT, website TEXT, imprint TEXT,
  country TEXT, register TEXT, vat TEXT, category TEXT, status TEXT, note TEXT, risk INTEGER, flags TEXT, email_ok INTEGER, code TEXT, verified TEXT);
CREATE TABLE IF NOT EXISTS sessions(token TEXT PRIMARY KEY, kind TEXT, ref INTEGER, created TEXT);
CREATE TABLE IF NOT EXISTS orders(id INTEGER PRIMARY KEY, created TEXT, provider_id INTEGER, package TEXT, months INTEGER, areas TEXT, price REAL, net REAL, vat REAL, gross REAL,
  company TEXT, contact TEXT, email TEXT, phone TEXT, address TEXT, vatid TEXT, country TEXT, note TEXT, listing TEXT, status TEXT, active_from TEXT, active_until TEXT, clicks INTEGER DEFAULT 0, lang TEXT);
CREATE TABLE IF NOT EXISTS payments(id INTEGER PRIMARY KEY, created TEXT, order_id INTEGER, method TEXT, provider TEXT, mode TEXT, amount REAL, status TEXT, reference TEXT, token TEXT,
  ext_id TEXT, ext_capture TEXT, checkout_url TEXT, iban TEXT, holder TEXT, mandate_ref TEXT, mandate_date TEXT, paid_at TEXT, refunded REAL DEFAULT 0, log TEXT DEFAULT '[]');
CREATE TABLE IF NOT EXISTS invoices(id INTEGER PRIMARY KEY, number TEXT UNIQUE, order_id INTEGER, payment_id INTEGER, date TEXT, due TEXT, period_from TEXT, period_to TEXT,
  net REAL, vat_rate REAL, vat REAL, gross REAL, vat_note TEXT, kind TEXT DEFAULT 'rechnung');
CREATE TABLE IF NOT EXISTS leads(id INTEGER PRIMARY KEY, created TEXT, kind TEXT, name TEXT, company TEXT, email TEXT, payload TEXT, status TEXT DEFAULT 'neu');
CREATE TABLE IF NOT EXISTS subscribers(id INTEGER PRIMARY KEY, created TEXT, email TEXT UNIQUE, status TEXT, token TEXT, confirmed TEXT);
CREATE TABLE IF NOT EXISTS reports(id INTEGER PRIMARY KEY, created TEXT, target TEXT, reason TEXT, status TEXT DEFAULT 'neu');
CREATE TABLE IF NOT EXISTS tracks(day TEXT, section TEXT, n INTEGER, PRIMARY KEY(day, section));
CREATE TABLE IF NOT EXISTS clicks(day TEXT, target TEXT, n INTEGER, PRIMARY KEY(day, target));
CREATE TABLE IF NOT EXISTS assistant(day TEXT, q TEXT, hits INTEGER);
CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY, v TEXT);
CREATE TABLE IF NOT EXISTS webhooks(id INTEGER PRIMARY KEY, created TEXT, source TEXT, event_id TEXT UNIQUE, type TEXT, ok INTEGER);
""")

now = lambda: dt.datetime.now().replace(microsecond=0).isoformat()
today = lambda: dt.date.today().isoformat()
def q(sql, a=(), one=False):
    with LOCK:
        cur = db.execute(sql, a); db.commit()
        r = cur.fetchall(); return (dict(r[0]) if r else None) if one else [dict(x) for x in r]
def ins(sql, a=()):
    with LOCK:
        cur = db.execute(sql, a); db.commit(); return cur.lastrowid
def err(msg, code=400): return JSONResponse({"error": msg}, status_code=code)
def lang(req): return "en" if (req.headers.get("x-lang") or "").startswith("en") else "de"
def T(req, de, en): return en if lang(req) == "en" else de

def hash_pw(pw, salt=None):
    salt = salt or secrets.token_hex(8)
    return salt + "$" + hashlib.scrypt(pw.encode(), salt=salt.encode(), n=2**14, r=8, p=1).hex()
def check_pw(pw, h):
    try: salt = h.split("$")[0]; return secrets.compare_digest(hash_pw(pw, salt), h)
    except Exception: return False
if not q("SELECT v FROM settings WHERE k='admin_pw'", one=True):
    ins("INSERT INTO settings VALUES('admin_pw', ?)", (hash_pw(C.ADMIN_PASSWORD_INITIAL),))

def session(token, kind):
    if not token: return None
    s = q("SELECT * FROM sessions WHERE token=? AND kind=?", (token, kind), one=True)
    return s["ref"] if s else None
def provider_of(req):
    pid = session(req.headers.get("x-provider-token"), "provider")
    return q("SELECT * FROM providers WHERE id=?", (pid,), one=True) if pid else None
def is_admin(req): return session(req.headers.get("x-admin-token"), "admin") is not None

async def body(req):
    try: return await req.json()
    except Exception: return {}

# ---------------------------------------------------------------- Allgemein
@app.get("/api/health")
def health(): return {"ok": True, "time": now()}

@app.get("/api/payments/methods")
def methods(request: Request):
    return {"methods": P.methods_public(lang(request)), "bank_sample": C.BANK_IS_SAMPLE, "vat_rate": C.VAT_RATE, "due_days": C.INVOICE_DUE_DAYS}

@app.post("/api/track")
async def track(request: Request):
    b = await body(request); s = str(b.get("section") or b.get("page") or "seite")[:80]
    ins("INSERT INTO tracks VALUES(?,?,1) ON CONFLICT(day,section) DO UPDATE SET n=n+1", (today(), s)); return Response(status_code=204)

@app.post("/api/click")
async def click(request: Request):
    b = await body(request); t = str(b.get("target") or b.get("url") or "")[:200]
    ins("INSERT INTO clicks VALUES(?,?,1) ON CONFLICT(day,target) DO UPDATE SET n=n+1", (today(), t))
    if b.get("order"): q("UPDATE orders SET clicks=clicks+1 WHERE id=?", (b["order"],))
    return Response(status_code=204)

@app.post("/api/assistant/log")
async def alog(request: Request):
    b = await body(request); ins("INSERT INTO assistant VALUES(?,?,?)", (today(), re.sub(r"\S+@\S+", "[E-Mail]", str(b.get("q", "")))[:300], int(b.get("hits") or 0))); return Response(status_code=204)

@app.get("/api/stats/public")
def stats_public():
    pv = q("SELECT COALESCE(SUM(n),0) n FROM tracks WHERE day>=?", ((dt.date.today()-dt.timedelta(days=30)).isoformat(),), one=True)["n"]
    subs = q("SELECT COUNT(*) n FROM subscribers WHERE status='bestätigt'", one=True)["n"]
    return {"pageviews_30d": pv, "subscribers": subs}

@app.post("/api/lead")
async def lead(request: Request):
    b = await body(request)
    if not b.get("email") or not re.match(r"[^@\s]+@[^@\s]+\.[^@\s]+", b["email"]): return err(T(request, "Bitte eine gültige E-Mail-Adresse angeben.", "Please enter a valid e-mail address."))
    i = ins("INSERT INTO leads(created,kind,name,company,email,payload) VALUES(?,?,?,?,?,?)", (now(), b.get("kind", "kontakt"), b.get("name", ""), b.get("company", ""), b["email"], json.dumps(b, ensure_ascii=False)))
    return {"id": i}

@app.post("/api/report")
async def report(request: Request):
    b = await body(request); i = ins("INSERT INTO reports(created,target,reason) VALUES(?,?,?)", (now(), str(b.get("target", ""))[:500], str(b.get("reason", b.get("text", "")))[:2000])); return {"id": i}

@app.post("/api/newsletter")
async def nl(request: Request):
    b = await body(request); e = (b.get("email") or "").strip().lower()
    if not re.match(r"[^@\s]+@[^@\s]+\.[^@\s]+", e): return err(T(request, "Bitte eine gültige E-Mail-Adresse angeben.", "Please enter a valid e-mail address."))
    tok = secrets.token_urlsafe(16)
    ins("INSERT INTO subscribers(created,email,status,token) VALUES(?,?,'ausstehend',?) ON CONFLICT(email) DO UPDATE SET token=excluded.token", (now(), e, tok))
    return {"ok": True, "mail": False}

@app.get("/api/newsletter/confirm")
def nl_confirm(token: str):
    s = q("SELECT * FROM subscribers WHERE token=?", (token,), one=True)
    if not s: return err("Link ungültig", 404)
    q("UPDATE subscribers SET status='bestätigt', confirmed=? WHERE id=?", (now(), s["id"])); return {"ok": True}

@app.get("/api/newsletter/unsubscribe")
def nl_unsub(token: str):
    q("DELETE FROM subscribers WHERE token=?", (token,)); return {"ok": True}

# ---------------------------------------------------------------- Anbieter-Konto
@app.post("/api/provider/register")
async def p_register(request: Request):
    b = await body(request)
    if b.get("website_hp"): return {"ok": True}
    need = ["company", "contact", "email", "password", "website", "country"]
    if any(not str(b.get(k, "")).strip() for k in need) or not (b.get("agb") and b.get("privacy")):
        return err(T(request, "Bitte füllen Sie alle Pflichtfelder aus und bestätigen Sie die Häkchen.", "Please fill in all required fields and confirm the checkboxes."))
    if len(b["password"]) < 8: return err(T(request, "Das Passwort muss mindestens 8 Zeichen haben.", "The password must have at least 8 characters."))
    email = b["email"].strip().lower()
    if q("SELECT id FROM providers WHERE email=?", (email,), one=True): return err(T(request, "Für diese E-Mail-Adresse gibt es bereits ein Konto.", "An account already exists for this e-mail address."), 409)
    flags = []; dom = email.split("@")[-1]
    if dom in {"gmail.com", "web.de", "gmx.de", "gmx.net", "yahoo.com", "outlook.com", "hotmail.com", "t-online.de"}: flags.append("Freemail-Adresse statt Firmendomain")
    site = re.sub(r"^https?://(www\.)?", "", b["website"].lower()).split("/")[0]
    if site and dom not in site and site not in dom: flags.append("E-Mail-Domain passt nicht zur Website")
    if not b.get("vat"): flags.append("Keine USt-IdNr. angegeben")
    status = "verifiziert" if C.DEMO_AUTOVERIFY else "in_pruefung"
    ins("""INSERT INTO providers(created,email,pw,company,contact,phone,website,imprint,country,register,vat,category,status,note,risk,flags,email_ok,verified)
        VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,'',?,?,0,?)""", (now(), email, hash_pw(b["password"]), b["company"].strip(), b["contact"].strip(), b.get("phone", ""), b["website"].strip(),
        b.get("imprint", ""), b.get("country", "DE"), b.get("register", ""), b.get("vat", ""), b.get("category", ""), status, len(flags) * 2, json.dumps(flags, ensure_ascii=False), now() if status == "verifiziert" else None))
    return {"ok": True, "mail": False, "status": status}

@app.post("/api/provider/login")
async def p_login(request: Request):
    b = await body(request); p = q("SELECT * FROM providers WHERE email=?", ((b.get("email") or "").strip().lower(),), one=True)
    if not p or not check_pw(b.get("password", ""), p["pw"]): return err(T(request, "E-Mail oder Passwort ist falsch.", "E-mail or password is incorrect."), 401)
    tok = secrets.token_urlsafe(24); ins("INSERT INTO sessions VALUES(?,?,?,?)", (tok, "provider", p["id"], now())); return {"token": tok}

@app.post("/api/provider/logout")
async def p_logout(request: Request):
    q("DELETE FROM sessions WHERE token=?", (request.headers.get("x-provider-token", ""),)); return {"ok": True}

@app.post("/api/provider/verify-email")
async def p_verify(request: Request):
    p = provider_of(request)
    if not p: return err("Nicht angemeldet", 401)
    b = await body(request)
    if p["code"] and b.get("code") != p["code"]: return err(T(request, "Der Code ist nicht korrekt.", "The code is incorrect."))
    q("UPDATE providers SET email_ok=1, status=CASE WHEN status='email_offen' THEN 'in_pruefung' ELSE status END WHERE id=?", (p["id"],)); return {"ok": True}

def pay_public(pay, req=None):
    if not pay: return None
    inv = q("SELECT * FROM invoices WHERE payment_id=? ORDER BY id DESC", (pay["id"],), one=True)
    out = {"id": pay["id"], "order_id": pay["order_id"], "token": pay["token"], "method": pay["method"], "method_name": P.METHODS[pay["method"]]["de"], "provider": pay["provider"], "mode": pay["mode"],
           "amount": pay["amount"], "status": pay["status"], "reference": pay["reference"], "checkout_url": pay["checkout_url"],
           "invoice": {"number": inv["number"], "date": inv["date"], "due": inv["due"], "url": f"/api/invoices/{pay['token']}.pdf"} if inv else None}
    if pay["method"] in ("invoice", "bank_transfer") and pay["status"] in ("offen", "ausstehend"):
        out["bank"] = {k: C.BANK[k] for k in ("holder", "iban", "bic", "bank")}; out["bank"]["sample"] = C.BANK_IS_SAMPLE; out["bank_sample"] = C.BANK_IS_SAMPLE
        out["qr"] = P.epc_qr_svg(pay["amount"], pay["reference"])
    if pay["method"] == "sepa_debit":
        out["sepa"] = {"iban_masked": P.iban_mask(pay["iban"]) if pay["iban"] else "", "mandate_ref": pay["mandate_ref"], "creditor_id": C.BANK["creditor_id"], "prenotification_days": C.SEPA_PRENOTIFICATION_DAYS,
                       "collection_date": (dt.date.fromisoformat(str(pay["created"])[:10]) + dt.timedelta(days=C.SEPA_PRENOTIFICATION_DAYS)).isoformat()}
    return out

@app.get("/api/provider/me")
def p_me(request: Request):
    p = provider_of(request)
    if not p: return err("Nicht angemeldet", 401)
    orders = q("SELECT * FROM orders WHERE provider_id=? ORDER BY id DESC", (p["id"],))
    out = []
    for o in orders:
        pay = q("SELECT * FROM payments WHERE order_id=? ORDER BY id DESC", (o["id"],), one=True)
        out.append({"id": o["id"], "created": o["created"], "package": o["package"], "status": o["status"], "gross": o["gross"], "listing": json.loads(o["listing"] or "{}"), "payment": pay_public(pay)})
    prov = {k: p[k] for k in ("id", "email", "company", "contact", "status", "note", "country", "vat")}
    return {"provider": prov, "orders": out}

# ---------------------------------------------------------------- Bestellung + Zahlung
def next_invoice_number():
    y = dt.date.today().year
    n = q("SELECT COUNT(*) n FROM invoices WHERE number LIKE ?", (f"RE-{y}-%",), one=True)["n"] + 1
    return f"RE-{y}-{n:05d}"

def make_invoice(order, pay):
    ex = q("SELECT * FROM invoices WHERE payment_id=?", (pay["id"],), one=True)
    if ex: return ex
    rate, note = P.vat_for(order["country"], order["vatid"])
    d0 = dt.date.today(); due = d0 + dt.timedelta(days=C.INVOICE_DUE_DAYS if pay["method"] == "invoice" else 7)
    pf = order["active_from"] or d0.isoformat(); pt = order["active_until"] or (d0 + dt.timedelta(days=30 * order["months"])).isoformat()
    i = ins("INSERT INTO invoices(number,order_id,payment_id,date,due,period_from,period_to,net,vat_rate,vat,gross,vat_note) VALUES(?,?,?,?,?,?,?,?,?,?,?,?)",
            (next_invoice_number(), order["id"], pay["id"], d0.isoformat(), due.isoformat(), pf, pt, order["net"], rate, order["vat"], order["gross"], note))
    return q("SELECT * FROM invoices WHERE id=?", (i,), one=True)

def log_pay(pid, text):
    p = q("SELECT log FROM payments WHERE id=?", (pid,), one=True); l = json.loads(p["log"] or "[]"); l.append([now(), text])
    q("UPDATE payments SET log=? WHERE id=?", (json.dumps(l, ensure_ascii=False), pid))

def mark_paid(pid, how, ext_capture=None):
    pay = q("SELECT * FROM payments WHERE id=?", (pid,), one=True)
    if not pay or pay["status"] == "bezahlt": return pay
    q("UPDATE payments SET status='bezahlt', paid_at=?, ext_capture=COALESCE(?, ext_capture) WHERE id=?", (now(), ext_capture, pid)); log_pay(pid, "bezahlt · " + how)
    order = q("SELECT * FROM orders WHERE id=?", (pay["order_id"],), one=True)
    if order and order["status"] in ("neu", "bestätigt"): q("UPDATE orders SET status='bezahlt' WHERE id=?", (order["id"],))
    order = q("SELECT * FROM orders WHERE id=?", (pay["order_id"],), one=True)
    make_invoice(order_ctx(order), q("SELECT * FROM payments WHERE id=?", (pid,), one=True))
    return q("SELECT * FROM payments WHERE id=?", (pid,), one=True)

def order_ctx(o):
    o = dict(o); pk = C.PACKAGES[o["package"]]
    o["package_name"] = pk["name_en"] if o.get("lang") == "en" else pk["name"]; o["unit_price"] = o["price"]
    o["areas_list"] = json.loads(o["areas"] or "[]"); o["vat"] = o["vat"]; l = json.loads(o["listing"] or "{}"); o["title"] = l.get("title", "")
    o["vatid_display"] = o["vatid"]; return o

@app.post("/api/order")
async def order(request: Request):
    p = provider_of(request); L = lang(request)
    if not p: return err(T(request, "Bitte melden Sie sich mit Ihrem Anbieter-Konto an.", "Please sign in with your provider account."), 401)
    if p["status"] != "verifiziert": return err(T(request, "Ihr Konto ist noch nicht verifiziert.", "Your account has not been verified yet."), 403)
    b = await body(request); pkg = C.PACKAGES.get(b.get("package"))
    if not pkg: return err("Unbekanntes Paket")
    areas = [a for a in (b.get("areas") or []) if a in C.AREAS]
    if pkg["kind"] != "request" and not areas: return err(T(request, "Bitte wählen Sie mindestens einen Bereich.", "Please choose at least one section."))
    if pkg["kind"] == "premium":
        if pkg["areas"] == 6: areas = list(C.AREAS)
        elif len(areas) != pkg["areas"]: return err(T(request, f"Für dieses Paket wählen Sie bitte genau {pkg['areas']} Bereich(e).", f"Please choose exactly {pkg['areas']} section(s) for this package."))
    if not (b.get("agb") and b.get("privacy")): return err(T(request, "Bitte bestätigen Sie AGB und Datenschutz.", "Please accept the terms and privacy policy."))
    listing = b.get("listing") or {}
    if not str(listing.get("title", "")).strip(): return err(T(request, "Bitte geben Sie einen Titel an.", "Please enter a title."))
    months = max(C.MIN_MONTHS, min(24, int(b.get("months") or C.MIN_MONTHS))) if pkg["kind"] == "premium" else 0
    country = (p["country"] or "DE")[:2].upper(); vatid = (b.get("vat") or p["vat"] or "").strip()
    net = P.money((pkg["price"] or 0) * months); rate, _ = P.vat_for(country, vatid); vat = P.money(net * P.money(rate)); gross = net + vat
    method = b.get("payment_method") if pkg["kind"] == "premium" else None
    if pkg["kind"] == "premium" and method not in P.METHODS: return err(T(request, "Bitte wählen Sie eine Zahlungsart.", "Please choose a payment method."))
    if method == "sepa_debit":
        if not P.iban_valid(b.get("sepa_iban", "")): return err(T(request, "Die IBAN ist ungültig.", "The IBAN is invalid."))
        if not str(b.get("sepa_holder", "")).strip() or not b.get("sepa_mandate"): return err(T(request, "Bitte Kontoinhaber angeben und das SEPA-Mandat erteilen.", "Please enter the account holder and grant the SEPA mandate."))
    status = {"free": "neu", "request": "anfrage", "premium": "neu"}[pkg["kind"]]
    oid = ins("""INSERT INTO orders(created,provider_id,package,months,areas,price,net,vat,gross,company,contact,email,phone,address,vatid,country,note,listing,status,lang)
        VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""", (now(), p["id"], b["package"], months, json.dumps(areas), pkg["price"] or 0, float(net), float(vat), float(gross),
        p["company"], b.get("contact") or p["contact"], p["email"], b.get("phone", ""), b.get("address", ""), vatid, country, b.get("note", ""), json.dumps(listing, ensure_ascii=False), status, L))
    res = {"id": oid, "price": float(net), "net": float(net), "vat": float(vat), "gross": float(gross), "status": status}
    if pkg["kind"] != "premium": return res
    ref = f"ITAIHR {oid:05d} K{p['id']:05d}"
    via = P.METHODS[method]["via"]; md = P.mode(method)
    pid = ins("INSERT INTO payments(created,order_id,method,provider,mode,amount,status,reference,token) VALUES(?,?,?,?,?,?,?,?,?)",
              (now(), oid, method, via, md, float(gross), "offen", ref, secrets.token_urlsafe(18)))
    pay = q("SELECT * FROM payments WHERE id=?", (pid,), one=True); o = order_ctx(q("SELECT * FROM orders WHERE id=?", (oid,), one=True))
    ret = C.PUBLIC_RETURN_URL or str(b.get("return_url") or "")[:500] or "https://www.perplexity.ai"
    try:
        if method == "invoice":
            q("UPDATE orders SET status='bestätigt' WHERE id=?", (oid,)); make_invoice(o, pay); log_pay(pid, "Rechnung erstellt")
        elif method == "bank_transfer":
            q("UPDATE payments SET status='ausstehend' WHERE id=?", (pid,)); make_invoice(o, pay); log_pay(pid, "Vorkasse-Rechnung erstellt")
        elif method == "sepa_debit":
            iban = re.sub(r"\s+", "", b["sepa_iban"]).upper(); mref = f"ITAIHR-M-{p['id']:05d}-{oid:05d}"
            q("UPDATE payments SET status='ausstehend', iban=?, holder=?, mandate_ref=?, mandate_date=? WHERE id=?", (iban, b["sepa_holder"].strip(), mref, today(), pid))
            q("UPDATE orders SET status='bestätigt' WHERE id=?", (oid,)); make_invoice(o, q("SELECT * FROM payments WHERE id=?", (pid,), one=True)); log_pay(pid, f"SEPA-Mandat {mref} erteilt")
        elif md == "demo":
            q("UPDATE payments SET status='ausstehend' WHERE id=?", (pid,)); log_pay(pid, "Testmodus: Checkout simuliert")
        elif via == "stripe":
            sid, url = P.stripe_checkout(pay, o, ret, L); q("UPDATE payments SET status='ausstehend', ext_id=?, checkout_url=? WHERE id=?", (sid, url, pid)); log_pay(pid, "Stripe Checkout " + sid)
        elif via == "paypal":
            ppid, url = P.paypal_create(pay, o, ret, L); q("UPDATE payments SET status='ausstehend', ext_id=?, checkout_url=? WHERE id=?", (ppid, url, pid)); log_pay(pid, "PayPal Order " + ppid)
    except Exception as e:
        q("UPDATE payments SET status='fehlgeschlagen' WHERE id=?", (pid,)); log_pay(pid, "Fehler: " + str(e))
        return err(T(request, "Die Zahlung konnte nicht gestartet werden: ", "The payment could not be started: ") + str(e), 502)
    res["payment"] = pay_public(q("SELECT * FROM payments WHERE id=?", (pid,), one=True))
    return res

def refresh_external(pay):
    """Status bei Stripe/PayPal abfragen – funktioniert auch ohne erreichbare Webhooks."""
    if pay["status"] != "ausstehend" or pay["mode"] == "demo" or not pay["ext_id"]: return pay
    try:
        if pay["provider"] == "stripe":
            s = P.stripe_status(pay["ext_id"])
            if s["paid"]: return mark_paid(pay["id"], "Stripe", s["intent"])
            if s["expired"]: q("UPDATE payments SET status='abgebrochen' WHERE id=?", (pay["id"],))
        elif pay["provider"] == "paypal":
            s = P.paypal_status(pay["ext_id"])
            if s["paid"]: return mark_paid(pay["id"], "PayPal", s["capture"])
    except Exception as e: log_pay(pay["id"], "Statusabfrage: " + str(e))
    return q("SELECT * FROM payments WHERE id=?", (pay["id"],), one=True)

@app.get("/api/payments/{pid}")
def pay_status(pid: int, t: str):
    pay = q("SELECT * FROM payments WHERE id=? AND token=?", (pid, t), one=True)
    if not pay: return err("Zahlung nicht gefunden", 404)
    return pay_public(refresh_external(pay))

@app.post("/api/payments/{pid}/simulate")
async def pay_simulate(pid: int, request: Request):
    b = await body(request); pay = q("SELECT * FROM payments WHERE id=? AND token=?", (pid, b.get("t", "")), one=True)
    if not pay: return err("Zahlung nicht gefunden", 404)
    if pay["mode"] != "demo": return err("Nur im Testmodus möglich", 403)
    if b.get("outcome") == "paid": pay = mark_paid(pid, "Testmodus")
    else: q("UPDATE payments SET status='abgebrochen' WHERE id=?", (pid,)); log_pay(pid, "Testmodus: abgebrochen"); pay = q("SELECT * FROM payments WHERE id=?", (pid,), one=True)
    return pay_public(pay)

@app.post("/api/payments/{pid}/retry")
async def pay_retry(pid: int, request: Request):
    """Abgebrochene/fehlgeschlagene Zahlung mit anderer Zahlungsart neu starten."""
    b = await body(request); old = q("SELECT * FROM payments WHERE id=? AND token=?", (pid, b.get("t", "")), one=True)
    if not old or old["status"] not in ("abgebrochen", "fehlgeschlagen", "ausstehend"): return err("Neustart nicht möglich", 409)
    p = provider_of(request); o = q("SELECT * FROM orders WHERE id=?", (old["order_id"],), one=True)
    if not p or o["provider_id"] != p["id"]: return err("Nicht angemeldet", 401)
    q("UPDATE payments SET status='storniert' WHERE id=?", (pid,)); log_pay(pid, "ersetzt durch neuen Versuch")
    method = b.get("method") or old["method"]
    if method not in P.METHODS or method == "sepa_debit": return err("Bitte Rechnung, Überweisung oder einen Online-Zahlungsdienst wählen.")
    via = P.METHODS[method]["via"]; md = P.mode(method)
    nid = ins("INSERT INTO payments(created,order_id,method,provider,mode,amount,status,reference,token) VALUES(?,?,?,?,?,?,?,?,?)",
              (now(), o["id"], method, via, md, o["gross"], "offen", old["reference"], secrets.token_urlsafe(18)))
    pay = q("SELECT * FROM payments WHERE id=?", (nid,), one=True); oc = order_ctx(o); ret = C.PUBLIC_RETURN_URL or str(b.get("return_url") or "")[:500]
    try:
        if method in ("invoice", "bank_transfer"):
            q("UPDATE payments SET status=? WHERE id=?", ("offen" if method == "invoice" else "ausstehend", nid)); make_invoice(oc, pay)
            if method == "invoice": q("UPDATE orders SET status='bestätigt' WHERE id=?", (o["id"],))
        elif md == "demo": q("UPDATE payments SET status='ausstehend' WHERE id=?", (nid,))
        elif via == "stripe":
            sid, url = P.stripe_checkout(pay, oc, ret, o["lang"]); q("UPDATE payments SET status='ausstehend', ext_id=?, checkout_url=? WHERE id=?", (sid, url, nid))
        else:
            ppid, url = P.paypal_create(pay, oc, ret, o["lang"]); q("UPDATE payments SET status='ausstehend', ext_id=?, checkout_url=? WHERE id=?", (ppid, url, nid))
    except Exception as e:
        q("UPDATE payments SET status='fehlgeschlagen' WHERE id=?", (nid,)); return err(str(e), 502)
    return pay_public(q("SELECT * FROM payments WHERE id=?", (nid,), one=True))

@app.get("/api/invoices/{token}.pdf")
def invoice_pdf(token: str, lang_: str = ""):
    pay = q("SELECT * FROM payments WHERE token=?", (token,), one=True)
    inv = pay and q("SELECT * FROM invoices WHERE payment_id=?", (pay["id"],), one=True)
    if not inv: return err("Rechnung nicht gefunden", 404)
    o = order_ctx(q("SELECT * FROM orders WHERE id=?", (pay["order_id"],), one=True))
    pay = dict(pay); pay["iban_masked"] = P.iban_mask(pay["iban"]) if pay["iban"] else ""
    pdf = INV.render(inv, o, pay, o.get("lang") or "de")
    return Response(pdf, media_type="application/pdf", headers={"Content-Disposition": f'inline; filename="{inv["number"]}.pdf"'})

# ---------------------------------------------------------------- Webhooks
@app.post("/api/webhooks/stripe")
async def wh_stripe(request: Request, stripe_signature: str = Header(default="")):
    raw = await request.body()
    if not P.stripe_verify(raw, stripe_signature): return err("Signatur ungültig", 400)
    ev = json.loads(raw)
    try: ins("INSERT INTO webhooks(created,source,event_id,type,ok) VALUES(?,?,?,?,1)", (now(), "stripe", ev["id"], ev["type"]))
    except sqlite3.IntegrityError: return {"received": True, "duplicate": True}
    obj = ev["data"]["object"]; pid = (obj.get("metadata") or {}).get("payment_id") or obj.get("client_reference_id")
    if pid:
        if ev["type"] in ("checkout.session.completed", "checkout.session.async_payment_succeeded") and obj.get("payment_status") == "paid": mark_paid(int(pid), "Stripe-Webhook", obj.get("payment_intent"))
        elif ev["type"] in ("checkout.session.expired", "checkout.session.async_payment_failed"): q("UPDATE payments SET status='abgebrochen' WHERE id=? AND status!='bezahlt'", (int(pid),))
        elif ev["type"] == "charge.refunded": q("UPDATE payments SET status='erstattet' WHERE id=?", (int(pid),))
    return {"received": True}

@app.post("/api/webhooks/paypal")
async def wh_paypal(request: Request):
    ev = await body(request)
    if not P.paypal_verify({k.lower(): v for k, v in request.headers.items()}, ev): return err("Signatur ungültig", 400)
    try: ins("INSERT INTO webhooks(created,source,event_id,type,ok) VALUES(?,?,?,?,1)", (now(), "paypal", ev.get("id"), ev.get("event_type")))
    except sqlite3.IntegrityError: return {"received": True, "duplicate": True}
    r = ev.get("resource") or {}; t = ev.get("event_type", "")
    if t == "CHECKOUT.ORDER.APPROVED":
        pay = q("SELECT * FROM payments WHERE ext_id=?", (r.get("id"),), one=True)
        if pay: refresh_external(pay)
    elif t == "PAYMENT.CAPTURE.COMPLETED":
        pid = r.get("custom_id")
        if pid: mark_paid(int(pid), "PayPal-Webhook", r.get("id"))
    elif t in ("PAYMENT.CAPTURE.REFUNDED", "PAYMENT.CAPTURE.REVERSED"):
        q("UPDATE payments SET status='erstattet' WHERE ext_capture=?", (r.get("id"),))
    return {"received": True}

# ---------------------------------------------------------------- Verwaltung
def admin_guard(request):
    return None if is_admin(request) else err("Nicht angemeldet", 401)

@app.post("/api/admin/login")
async def a_login(request: Request):
    b = await body(request); h = q("SELECT v FROM settings WHERE k='admin_pw'", one=True)["v"]
    if not check_pw(b.get("password", ""), h): return err("Passwort falsch", 401)
    tok = secrets.token_urlsafe(24); ins("INSERT INTO sessions VALUES(?,?,?,?)", (tok, "admin", 1, now())); return {"token": tok}

@app.post("/api/admin/password")
async def a_pw(request: Request):
    if (g := admin_guard(request)): return g
    b = await body(request)
    if len(b.get("new", "")) < 10: return err("Mindestens 10 Zeichen")
    q("UPDATE settings SET v=? WHERE k='admin_pw'", (hash_pw(b["new"]),)); q("DELETE FROM sessions WHERE kind='admin'"); return {"ok": True}

@app.post("/api/admin/jobs/refresh")
async def a_jobs(request: Request):
    if (g := admin_guard(request)): return g
    return {"started": False}

@app.get("/api/admin/summary")
def a_summary(request: Request):
    if (g := admin_guard(request)): return g
    since = (dt.date.today() - dt.timedelta(days=30)).isoformat()
    c = lambda sql, a=(): q(sql, a, one=True)["n"]
    counts = {"providers_pruefung": c("SELECT COUNT(*) n FROM providers WHERE status='in_pruefung'"), "providers_verifiziert": c("SELECT COUNT(*) n FROM providers WHERE status='verifiziert'"),
              "reports_neu": c("SELECT COUNT(*) n FROM reports WHERE status='neu'"), "orders_aktiv": c("SELECT COUNT(*) n FROM orders WHERE status='aktiv'"),
              "leads_neu": c("SELECT COUNT(*) n FROM leads WHERE status='neu'"), "subs_bestaetigt": c("SELECT COUNT(*) n FROM subscribers WHERE status='bestätigt'"),
              "subs_ausstehend": c("SELECT COUNT(*) n FROM subscribers WHERE status='ausstehend'"),
              "payments_offen": c("SELECT COUNT(*) n FROM payments WHERE status IN ('offen','ausstehend')")}
    revenue = q("SELECT COALESCE(SUM(amount),0) n FROM payments WHERE status='bezahlt'", one=True)["n"]
    pipeline = q("SELECT COALESCE(SUM(amount),0) n FROM payments WHERE status IN ('offen','ausstehend')", one=True)["n"]
    return {"counts": counts, "revenue": revenue, "pipeline": pipeline, "mail": False, "jobs": {"count": 0, "stand": None, "running": False},
            "daily": q("SELECT day, SUM(n) n FROM tracks WHERE day>=? GROUP BY day ORDER BY day", (since,)),
            "sections": q("SELECT section, SUM(n) n FROM tracks WHERE day>=? GROUP BY section ORDER BY n DESC LIMIT 10", (since,)),
            "clicks": q("SELECT target, SUM(n) n FROM clicks WHERE day>=? GROUP BY target ORDER BY n DESC LIMIT 10", (since,))}

def list_rows(tab):
    if tab == "providers": return q("SELECT id,created,email,company,contact,phone,website,imprint,country,register,vat,category,status,note,risk,flags,email_ok,verified FROM providers ORDER BY id DESC")
    if tab == "orders": return q("SELECT id,created,package,months,gross AS price,company,contact,email,address,vatid AS vat,note,listing,active_from,active_until,clicks,status FROM orders ORDER BY id DESC")
    if tab == "payments":
        rows = q("""SELECT p.id,p.created,p.order_id,p.method,p.provider,p.mode,p.amount,p.status,p.reference,p.token,p.paid_at,p.refunded,p.mandate_ref,p.iban,p.holder,p.log,
                    o.company,o.email,o.package,i.number AS invoice_no,i.due FROM payments p LEFT JOIN orders o ON o.id=p.order_id LEFT JOIN invoices i ON i.payment_id=p.id ORDER BY p.id DESC""")
        for r in rows: r["iban"] = P.iban_mask(r["iban"]) if r["iban"] else ""; r["method_name"] = P.METHODS[r["method"]]["de"]
        return rows
    if tab == "reports": return q("SELECT * FROM reports ORDER BY id DESC")
    if tab == "leads": return q("SELECT * FROM leads ORDER BY id DESC")
    if tab == "subscribers": return q("SELECT id,email,status,created,confirmed FROM subscribers ORDER BY id DESC")
    if tab == "assistant": return q("SELECT day,q,hits FROM assistant ORDER BY rowid DESC LIMIT 500")
    return []

@app.get("/api/admin/list/{tab}")
def a_list(tab: str, request: Request):
    if (g := admin_guard(request)): return g
    return list_rows(tab)

@app.get("/api/admin/export/{tab}")
def a_export(tab: str, request: Request):
    if (g := admin_guard(request)): return g
    rows = list_rows(tab); buf = io.StringIO()
    if rows:
        w = csv.DictWriter(buf, fieldnames=list(rows[0].keys()), delimiter=";"); w.writeheader(); w.writerows(rows)
    return Response("\ufeff" + buf.getvalue(), media_type="text/csv; charset=utf-8")

@app.patch("/api/admin/orders/{oid}")
async def a_order(oid: int, request: Request):
    if (g := admin_guard(request)): return g
    b = await body(request); st = b.get("status")
    o = q("SELECT * FROM orders WHERE id=?", (oid,), one=True)
    if not o: return err("nicht gefunden", 404)
    if st == "aktiv" and not o["active_from"]:
        f = dt.date.today(); u = f + dt.timedelta(days=30 * max(1, o["months"] or 1))
        q("UPDATE orders SET active_from=?, active_until=? WHERE id=?", (f.isoformat(), u.isoformat(), oid))
    q("UPDATE orders SET status=? WHERE id=?", (st, oid)); return {"ok": True}

@app.patch("/api/admin/providers/{pid}")
async def a_prov(pid: int, request: Request):
    if (g := admin_guard(request)): return g
    b = await body(request)
    q("UPDATE providers SET status=?, note=?, verified=CASE WHEN ?='verifiziert' AND verified IS NULL THEN ? ELSE verified END WHERE id=?", (b.get("status"), b.get("note", ""), b.get("status"), now(), pid))
    if b.get("status") in ("abgelehnt", "gesperrt"): q("UPDATE orders SET status='storniert' WHERE provider_id=? AND status IN ('neu','bestätigt','aktiv')", (pid,))
    return {"ok": True}

@app.patch("/api/admin/reports/{rid}")
async def a_rep(rid: int, request: Request):
    if (g := admin_guard(request)): return g
    q("UPDATE reports SET status=? WHERE id=?", ((await body(request)).get("status"), rid)); return {"ok": True}

@app.patch("/api/admin/leads/{lid}")
async def a_lead(lid: int, request: Request):
    if (g := admin_guard(request)): return g
    q("UPDATE leads SET status=? WHERE id=?", ((await body(request)).get("status"), lid)); return {"ok": True}

@app.delete("/api/admin/subscribers/{sid}")
def a_sub(sid: int, request: Request):
    if (g := admin_guard(request)): return g
    q("DELETE FROM subscribers WHERE id=?", (sid,)); return {"ok": True}

@app.patch("/api/admin/payments/{pid}")
async def a_pay(pid: int, request: Request):
    """Zahlungseingang manuell buchen (Überweisung/Rechnung) oder stornieren."""
    if (g := admin_guard(request)): return g
    st = (await body(request)).get("status")
    if st == "bezahlt": mark_paid(pid, "manuell gebucht")
    elif st in ("offen", "ausstehend", "storniert", "fehlgeschlagen", "abgebrochen"): q("UPDATE payments SET status=? WHERE id=?", (st, pid)); log_pay(pid, f"Status manuell: {st}")
    else: return err("Status unbekannt")
    return {"ok": True}

@app.post("/api/admin/payments/{pid}/refund")
async def a_refund(pid: int, request: Request):
    """Erstattung: Stripe Refunds API, PayPal Captures Refund API oder manuelle Rücküberweisung."""
    if (g := admin_guard(request)): return g
    pay = q("SELECT * FROM payments WHERE id=?", (pid,), one=True)
    if not pay or pay["status"] != "bezahlt": return err("Nur bezahlte Zahlungen können erstattet werden")
    amt = (await body(request)).get("amount")
    try:
        if pay["mode"] != "demo" and pay["provider"] == "stripe" and pay["ext_capture"]: P.stripe_refund(pay["ext_capture"], amt); how = "Stripe-Erstattung"
        elif pay["mode"] != "demo" and pay["provider"] == "paypal" and pay["ext_capture"]: P.paypal_refund(pay["ext_capture"], amt); how = "PayPal-Erstattung"
        else: how = "manuelle Rücküberweisung vermerkt" if pay["mode"] != "demo" else "Testmodus-Erstattung"
    except Exception as e: return err("Erstattung fehlgeschlagen: " + str(e), 502)
    q("UPDATE payments SET status='erstattet', refunded=? WHERE id=?", (float(amt or pay["amount"]), pid)); log_pay(pid, how)
    q("UPDATE orders SET status='storniert' WHERE id=?", (pay["order_id"],))
    return {"ok": True, "how": how}

@app.get("/api/admin/payments/sepa-export")
def a_sepa(request: Request, date: str = ""):
    """SEPA-Lastschriftdatei (pain.008.001.08) aller offenen Mandate für das Online-Banking."""
    if (g := admin_guard(request)): return g
    rows = q("SELECT * FROM payments WHERE method='sepa_debit' AND status='ausstehend'")
    if not rows: return err("Keine offenen Lastschriften", 404)
    cdate = date or (dt.date.today() + dt.timedelta(days=C.SEPA_PRENOTIFICATION_DAYS)).isoformat()
    xml = P.pain008([{"amount": r["amount"], "reference": r["reference"], "mandate_ref": r["mandate_ref"], "mandate_date": r["mandate_date"], "holder": r["holder"], "iban": r["iban"]} for r in rows], cdate)
    for r in rows: log_pay(r["id"], f"in SEPA-Datei zum {cdate}")
    return Response(xml, media_type="application/xml", headers={"Content-Disposition": f'attachment; filename="itaihr-sepa-{cdate}.xml"'})

@app.post("/api/admin/payments/camt")
async def a_camt(request: Request):
    """Kontoauszug (CAMT.053/054) hochladen: Gutschriften werden über den Verwendungszweck automatisch zugeordnet."""
    if (g := admin_guard(request)): return g
    b = await body(request)
    try: entries = P.parse_camt053(b.get("xml", "").encode())
    except Exception: return err("Datei ist kein gültiger CAMT-Kontoauszug")
    open_ = q("SELECT * FROM payments WHERE status IN ('offen','ausstehend') AND method IN ('invoice','bank_transfer')")
    matched = []
    for e in entries:
        t = re.sub(r"\s+", " ", e["text"]).upper()
        for p in open_:
            num = re.search(r"ITAIHR (\d{5})", p["reference"]).group(1)
            if (p["reference"].upper() in t or f"ITAIHR{num}" in t.replace(" ", "") or f"ITAIHR {num}" in t) and abs(e["amount"] - p["amount"]) < 0.01:
                mark_paid(p["id"], f"Kontoauszug {e['date']}"); matched.append(p["id"]); open_.remove(p); break
    return {"entries": len(entries), "matched": matched}

@app.get("/api/admin/invoices/{pid}.pdf")
def a_inv(pid: int, request: Request):
    if (g := admin_guard(request)): return g
    p = q("SELECT token FROM payments WHERE id=?", (pid,), one=True)
    return invoice_pdf(p["token"]) if p else err("nicht gefunden", 404)

@app.exception_handler(Exception)
async def on_err(request, exc): return err("Serverfehler: " + str(exc)[:200], 500)

if __name__ == "__main__":
    import uvicorn
    uvicorn.run(app, host="0.0.0.0", port=int(os.getenv("PORT", "8002")))
