/* AI-Tools, AI-Agenten, AI-Workflows für HR – Stand 18.11.2026. Angaben laut Hersteller-/Quellseite. */
window.ITAI_AI = {
  tools: [
    { n: 'Microsoft 365 Copilot', k: 'AI-Assistenten', d: 'AI-Assistent in Word, Excel, Outlook und Teams.', use: 'Richtlinien entwerfen, Teams-Meetings zusammenfassen, HR-Reports in Excel auswerten', o: 'Microsoft · USA', u: 'https://www.microsoft.com/de-de/microsoft-365/copilot/business' },
    { n: 'ChatGPT Business', k: 'AI-Assistenten', d: 'ChatGPT für Teams mit gemeinsamem Arbeitsbereich und Admin-Funktionen.', use: 'Stellenanzeigen, Interviewleitfäden, Schulungsunterlagen', o: 'OpenAI · USA', u: 'https://chatgpt.com/de-DE/business/' },
    { n: 'Claude', k: 'AI-Assistenten', d: 'AI-Assistent von Anthropic mit Team- und Enterprise-Tarifen, stark bei langen Dokumenten.', use: 'Betriebsvereinbarungen und Tarifverträge analysieren, Texte überarbeiten', o: 'Anthropic · USA', u: 'https://claude.com/pricing' },
    { n: 'Gemini für Google Workspace', k: 'AI-Assistenten', d: 'Generative AI in Gmail, Docs, Sheets und Meet.', use: 'E-Mails an Bewerbende, Onboarding-Dokumente, Auswertungen in Sheets', o: 'Google · USA', u: 'https://workspace.google.com/intl/de/solutions/ai/' },
    { n: 'Mistral Vibe (ehemals Le Chat)', k: 'AI-Assistenten', d: 'AI-Assistent des französischen Anbieters Mistral AI; für Firmen mit Enterprise-Tarif.', use: 'Europäische Alternative für Texte, Recherche und Zusammenfassungen', o: 'Mistral AI · Frankreich', u: 'https://mistral.ai/products/vibe/' },
    { n: 'Langdock', k: 'AI-Plattformen (EU)', d: 'AI-Plattform für Unternehmen: Chat mit verschiedenen Sprachmodellen, Assistenten, Agenten und Workflows.', use: 'Firmenweiter AI-Zugang inkl. eigener HR-Assistenten', o: 'Langdock · Deutschland', u: 'https://langdock.com/de/dsgvo-konforme-ki' },
    { n: 'DeepL Translator & Write', k: 'Schreiben & Übersetzen', d: 'AI-Übersetzung und Schreibassistent aus Köln.', use: 'Arbeitsverträge, Policies und Stellenanzeigen mehrsprachig bereitstellen', o: 'DeepL · Deutschland', u: 'https://www.deepl.com/de/pro' },
    { n: 'Textio', k: 'Schreiben & Übersetzen', d: 'AI-Schreibhilfe speziell für Stellenanzeigen und Feedback-Texte.', use: 'Inklusivere, wirksamere Stellenanzeigen und Leistungsbeurteilungen', o: 'Textio · USA', u: 'https://textio.com/' },
    { n: 'neuroflash', k: 'Schreiben & Übersetzen', d: 'AI-Textplattform für deutschsprachige Inhalte mit Markenstimme.', use: 'Employer-Branding-Texte und Karriereseiten', o: 'neuroflash · Deutschland', u: 'https://neuroflash.com/de/' },
    { n: 'tl;dv', k: 'Meetings & Video', d: 'AI-Meeting-Recorder für Zoom, Teams und Google Meet mit Zusammenfassungen.', use: 'Interview- und Meeting-Notizen (Einwilligung und Betriebsrat beachten)', o: 'tl;dv · Deutschland', u: 'https://tldv.io/de/' },
    { n: 'Synthesia', k: 'Meetings & Video', d: 'AI-Videoplattform mit Avataren und Sprachausgabe in vielen Sprachen.', use: 'Onboarding- und Compliance-Schulungsvideos ohne Dreh', o: 'Synthesia · Großbritannien', u: 'https://www.synthesia.io/de' },
    { n: 'HeyGen', k: 'Meetings & Video', d: 'AI-Videogenerator mit Avataren und Video-Übersetzung.', use: 'Mehrsprachige Willkommens- und Erklärvideos', o: 'HeyGen · USA', u: 'https://www.heygen.com/' }
  ],

  agents: [
    { n: 'Workday Agents (Sana)', k: 'In HR-Suiten', d: 'Talent Acquisition Agent sucht Kandidat:innen und plant Interviews; Payroll Agent prüft die Lohnabrechnung; orchestriert über Sana und das Agent System of Record.', u: 'https://www.workday.com/en-gb/ai-agents.html', q: 'Workday' },
    { n: 'SAP SuccessFactors – Joule Assistants', k: 'In HR-Suiten', d: 'Release 2H 2026: Joule Assistants über den gesamten Mitarbeiterlebenszyklus; Winston Screen und Interview Summary Agent im Recruiting (SmartRecruiters).', u: 'https://news.sap.com/2026/10/sap-successfactors-2h-2026-release/', q: 'SAP News' },
    { n: 'Oracle Fusion HCM – AI Agents', k: 'In HR-Suiten', d: 'Agentic Applications für Talent Management, z. B. Job Architect Agent und Intelligent Talent Profiles Agent.', u: 'https://www.oracle.com/news/announcement/oracle-adds-new-fusion-agentic-applications-and-ai-agents-to-help-improve-talent-management-2026-08-11/', q: 'Oracle' },
    { n: 'Factorial One', k: 'In HR-Suiten', d: 'AI-Agent für HR, Finanzen und IT: prüft Bewerbungen, plant Gespräche, erstellt Berichte – fragt vor jeder Aktion um Erlaubnis.', u: 'https://factorialhr.de/ki', q: 'Factorial' },
    { n: 'ServiceNow AI Agents for HR', k: 'HR-Service & Self-Service', d: 'AI-Agenten für HR-Tickets von der Anfrage bis zum Abschluss, inkl. Moveworks for HR und Voice Agents.', u: 'https://www.servicenow.com/products/hr-service-delivery/pricing.html', q: 'ServiceNow' },
    { n: 'Microsoft Employee Self-Service HR Agent', k: 'HR-Service & Self-Service', d: 'Agent in Microsoft 365 Copilot für Urlaub, Profiländerungen und HR-Fragen; Konnektoren zu Workday, ServiceNow und SAP SuccessFactors.', u: 'https://marketplace.microsoft.com/en-us/product/mscrm.employee_self_service_hr_agent', q: 'Microsoft Marketplace' },
    { n: 'Paradox (Workday)', k: 'Recruiting-Agenten', d: 'Candidate Experience Agent: beantwortet Bewerbendenfragen rund um die Uhr und vereinbart Termine – vor allem für Frontline-Recruiting.', u: 'https://www.paradox.ai/', q: 'Paradox' },
    { n: 'Eightfold AI Interviewer', k: 'Recruiting-Agenten', d: 'AI-gestützte Erstinterviews und Talent Agents; die Entscheidung bleibt laut Anbieter beim Menschen.', u: 'https://eightfold.ai/', q: 'Eightfold' }
  ],

  builders: [
    { n: 'Microsoft Copilot Studio', d: 'Eigene Agenten für Microsoft 365 und Teams bauen – Basis des Employee Self-Service Agent.', u: 'https://www.microsoft.com/de-de/microsoft-365/copilot/microsoft-copilot-studio' },
    { n: 'Langdock Agents', d: 'Agenten mit Firmenwissen ohne Programmierung, EU-Anbieter.', u: 'https://langdock.com/de' },
    { n: 'n8n AI Agents', d: 'Agenten in Workflows einbauen, selbst hostbar (Berlin).', u: 'https://n8n.io/' },
    { n: 'Make AI Agents', d: 'Fertige AI-Agenten und HR-Vorlagen im visuellen Builder.', u: 'https://www.make.com/solutions/automate-hr' }
  ],

  platforms: [
    { n: 'n8n', d: 'Über 350 HR-Workflow-Vorlagen der Community, z. B. CV-Screening, Interviewplanung, Onboarding.', u: 'https://n8n.io/workflows/categories/hr/', o: 'Deutschland · selbst hostbar' },
    { n: 'Make', d: 'Vorlagen für On- und Offboarding und AI-gestützte Lebenslaufprüfung.', u: 'https://www.make.com/solutions/automate-hr', o: 'Tschechien (EU)' },
    { n: 'Zapier', d: 'Tausende App-Verbindungen, inkl. HR-Software-Kategorie.', u: 'https://zapier.com/apps/categories/hr', o: 'USA' },
    { n: 'Power Automate', d: 'Workflows in der Microsoft-Welt (Outlook, Teams, SharePoint).', u: 'https://www.microsoft.com/de-de/power-platform/products/power-automate', o: 'USA' },
    { n: 'UiPath', d: 'RPA und agentische Automatisierung für komplexe Altsysteme, z. B. Lohn-Altsysteme.', u: 'https://www.uipath.com/de', o: 'USA/Rumänien' }
  ],

  /* r: Risiko-Ampel: gering | mittel | hoch – redaktionelle Einschätzung, keine Rechtsberatung */
  workflows: [
    { t: 'Stellenanzeige in 15 Minuten', area: 'Recruiting', r: 'gering', steps: ['Anforderungsprofil vom Fachbereich als Stichpunkte', 'AI-Assistent erstellt Entwurf im Corporate Wording', 'Prüfung auf AGG-konforme, inklusive Sprache', 'Freigabe durch HR und Veröffentlichung im ATS'], tools: 'ChatGPT/Copilot/Claude, Textio, ATS', note: 'Keine Bewerbenden-Daten nötig. Text immer menschlich prüfen.' },
    { t: 'Bewerbungseingang strukturieren', area: 'Recruiting', r: 'hoch', steps: ['Bewerbung geht im ATS oder Postfach ein', 'AI extrahiert Eckdaten (Qualifikation, Verfügbarkeit)', 'Zusammenfassung für Recruiter:in – keine automatische Absage', 'Entscheidung trifft ein Mensch, dokumentiert'], tools: 'n8n- oder Make-Vorlagen, ATS mit AI-Funktion', note: 'AI zur Auswahl von Bewerbenden ist Hochrisiko nach Anhang III EU AI Act (Pflichten gelten nach Digital Omnibus ab 02.12.2027). DSFA und Betriebsrat einbinden.', u: 'https://artificialintelligenceact.eu/de/annex/3/' },
    { t: 'Interviewtermine automatisch koordinieren', area: 'Recruiting', r: 'gering', steps: ['Kandidat:in erreicht Status „Interview“', 'Workflow schlägt freie Slots aus dem Kalender vor', 'Bestätigung, Teams-Link und Erinnerung per E-Mail', 'Interviewleitfaden geht an das Panel'], tools: 'n8n, Make, Power Automate, Kalender', note: 'Nur Kontaktdaten verarbeiten; Löschfristen im ATS beachten.' },
    { t: 'Onboarding ohne Zettelwirtschaft', area: 'Onboarding', r: 'gering', steps: ['Vertrag unterschrieben → Eintrag im HR-System', 'IT-Ticket für Laptop und Accounts wird erstellt', 'Willkommensnachricht und Buddy-Zuordnung in Teams/Slack', 'Checkliste für Tag 1, Woche 1 und Monat 1'], tools: 'HR-Software, n8n/Zapier, Teams/Slack, ServiceNow', note: 'Datenminimierung: nur die nötigen Stammdaten an die IT übergeben.' },
    { t: 'HR-FAQ-Agent für Mitarbeitende', area: 'HR-Service', r: 'mittel', steps: ['Handbuch, Richtlinien und Betriebsvereinbarungen als Wissensbasis', 'Agent beantwortet Fragen in Teams mit Quellenangabe', 'Unklare Fälle gehen als Ticket an HR', 'Monatliche Auswertung offener Fragen'], tools: 'Copilot Studio, Langdock, ServiceNow', note: 'Transparenzpflicht: Mitarbeitende müssen wissen, dass sie mit AI sprechen (Art. 50 EU AI Act). Betriebsrat nach §\u00a087 Abs. 1 Nr. 6 BetrVG beteiligen.' },
    { t: 'KI-Kompetenz nach Art. 4 nachweisen', area: 'Compliance', r: 'gering', steps: ['Rollen mit AI-Nutzung im HR-System markieren', 'Pflichtschulung automatisch zuweisen', 'Erinnerungen bis zum Abschluss', 'Nachweis im Personalakt bzw. LMS dokumentieren'], tools: 'LMS, HR-Software, Power Automate', note: 'Art. 4 EU AI Act verlangt ausreichende AI-Kompetenz der Beschäftigten, die AI nutzen.', u: 'https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:32024R1689' }
  ],

  rules: [
    { t: 'EU AI Act – Anhang III (Hochrisiko, u. a. Beschäftigung)', q: 'artificialintelligenceact.eu', u: 'https://artificialintelligenceact.eu/de/annex/3/' },
    { t: 'KI-Verordnung (EU) 2024/1689 – amtlicher Text', q: 'EUR-Lex', u: 'https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:32024R1689' },
    { t: 'Orientierungshilfe KI und Datenschutz', q: 'Datenschutzkonferenz (DSK)', u: 'https://www.datenschutzkonferenz-online.de/media/oh/20240506_DSK_Orientierungshilfe_KI_und_Datenschutz.pdf' },
    { t: 'Mitbestimmung bei technischen Einrichtungen – §\u00a087 BetrVG', q: 'Gesetze im Internet', u: 'https://www.gesetze-im-internet.de/betrvg/__87.html' },
    { t: 'KI-Sicherheit für Unternehmen', q: 'BSI', u: 'https://www.bsi.bund.de/DE/Themen/Unternehmen-und-Organisationen/Informationen-und-Empfehlungen/Kuenstliche-Intelligenz/kuenstliche-intelligenz_node.html' }
  ]
};
