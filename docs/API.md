# ArenaX API

Base path: /api. JSON responses. Mutations are available only in local development mode. Use Authorization: Bearer TOKEN for authenticated routes.

| Method | Path | Access | Purpose |
|---|---|---|---|
| GET | /health | Public | API status and mode |
| GET | /snapshot | Public | Teams, tournaments, entries, matches (no emails or passwords) |
| GET | /events | Public | Server-Sent Events change notices |
| POST | /auth/register | Local | Create captain account |
| POST | /auth/login | Local | Get JWT and user |
| GET | /me | Auth | Current user |
| POST | /teams | Auth | Create team |
| PUT | /teams/{id} | Owner/admin | Update unlocked team |
| POST | /tournaments | Admin | Create tournament |
| POST | /tournaments/{id}/entries | Owner/admin | Register team |
| DELETE | /tournaments/{id}/entries/{teamId} | Owner/admin | Withdraw team before start |
| POST | /tournaments/{id}/start | Admin | Generate bracket (must be full) |
| POST | /matches/{id}/result | Admin | Finalize best-of-three result |

Example score body: {"scoreA":2,"scoreB":1}

Example team body: {"name":"Nova Team","tag":"NT","region":"Nordics","color":"#a78bfa","players":["Nova","Pixel"]}

Example tournament body: {"name":"Community Cup","game":"Tactical Arena","description":"Open competition","capacity":4,"startAt":"2027-06-01T18:00:00Z"}

Errors: 400 invalid state/data, 401 missing/invalid authentication, 403 forbidden, 404 missing resource, 429 authentication rate limit. Browser SSE is a public change signal with no user information; the client then requests a new public snapshot.
