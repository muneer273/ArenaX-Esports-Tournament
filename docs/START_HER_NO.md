# Slik starter du ArenaX på Windows

1. Pakk ut ZIP-filen (Pakk ut alle).
2. Åpne mappen ArenaX. Du skal se run-windows.cmd, client, server og README.md.
3. Dobbeltklikk på run-windows.cmd. Første oppstart installerer npm-pakker og bygger prosjektet.
4. Når terminalen viser «Now listening on: http://localhost:5092», åpne http://localhost:5092.
5. Klikk Sign in og Admin demo. Ikke lukk terminalen mens appen kjører.

Du trenger Node.js 24 og .NET 10 SDK. Alternativt: start-api.cmd og start-client.cmd (to terminaler), og åpne http://localhost:5174.

## Test selv

- Gå til Tournaments, åpne Nordic Championship og se kampoppsettet.
- Som administrator kan du registrere ferdig stilling i en kamp som har to lag. Vinneren går automatisk videre.
- Opprett en turnering med fire plasser. Registrer fire lag, velg Start tournament, rapporter kampresultater og se vinneren.
- Logg ut. Logg inn som Captain demo og opprett ditt eget lag. Kapteinen kan kun endre egne lag, og påmelding er stengt etter turneringsstart.
- Åpne samme app i en annen nettleserfane. Resultater oppdateres automatisk.

## GitHub

Opprett et nytt, tomt privat repository (for eksempel ArenaX-Esports). Etter å ha gjennomgått prosjektet, åpner du CMD i ArenaX-mappen:

    git init
    git branch -M main
    git add .
    git status
    git commit -m "Initial ArenaX portfolio project"
    git remote add origin https://github.com/DITT_BRUKERNAVN/ArenaX-Esports.git
    git push -u origin main

Kontroller at node_modules, bin, obj, lokale databaser og eventuelle hemmeligheter ikke er lagt til. Først etter gjennomgang kan du gjøre repository offentlig. Prosjektet er laget med KI-assistanse; forstå løsningen og gjør gjerne egne endringer før du presenterer det i intervju.

## CV-forslag

**ArenaX – Esports Tournament Management System (2026)**

KI-assistert fullstack-prosjekt for turneringsadministrasjon med lagregistrering, automatisk kampoppsett, resultatoppfølging, rollebasert tilgang og sanntidsoppdateringer.

Teknologier: C#, ASP.NET Core, React, TypeScript, REST API, EF Core, SQLite, PostgreSQL, JWT, SSE, Docker, xUnit og Playwright.
