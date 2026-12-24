# Contrato de la API (base `/api`)

JSON en camelCase. Fechas `yyyy-MM-dd`, instantes ISO-8601. Todo salvo login exige `Authorization: Bearer`.
Errores: `{ "error": "mensaje en español" }` con 400, 401, 403, 404 o 409.
Roles: `Admin`, `Analyst`, `Auditor` (solo lectura).

## Tipos
- Status: `"Matched" | "Review" | "Unmatched" | "NoMoney" | "Duplicate" | "MissedWebhook" | "Approved" | "Rejected"`
  (UI: Cuadra solo, Por revisar, Sin cruce, Sin dinero, Cobro duplicado, Webhook perdido, Aprobado, Rechazado)
- `Order`: `{ id, number, customer, amount, date, channel, status, payer|null, received|null, score|null, ageDays }`
- `Signal`: `{ name, detail, points }`
- `AgentProposal`: `{ recommendation: "approve"|"reject"|"investigate", explanation, confidence, model, createdAt }`
- `Line` (movimiento sin orden): `{ id, date, description, amount, channel }`

## Endpoints
| Método y ruta | Rol | Cuerpo / respuesta |
|---|---|---|
| POST `/auth/login` | público | `{email,password}` → `{token,name,role,merchant}` |
| GET `/channels` | todos | `[{name,type:"Gateway"|"Bank"|"Wallet",orders,pending}]` |
| GET `/dashboard?channel=` | todos | ver abajo |
| GET `/orders?channel=&filter=all|matched|review|problems|pending&search=&page=1&pageSize=15` | todos | `{items:Order[],total}` |
| GET `/orders/{id}` | todos | `{order:Order, signals:Signal[], proposal:AgentProposal|null, notes:[{author,text,at}]}` |
| POST `/orders` | Admin, Analyst | `{customer,amount,channel}` → `Order` |
| POST `/orders/{id}/decision` | Admin, Analyst | `{approve:boolean, reason:string|null}` → `Order`. `reason` obligatorio al rechazar o si hay diferencia de monto. No se puede aprobar sin dinero (409) |
| POST `/orders/{id}/notes` | Admin, Analyst | `{text}` → 204 |
| POST `/orders/{id}/analyze` | Admin, Analyst | llama al agente → `AgentProposal` (503 si no hay key) |
| GET `/lines/unmatched` | todos | `Line[]` |
| POST `/lines/{id}/match` | Admin, Analyst | cruce manual o por lote: `{orderIds:number[], reason}` → 204. Usa `id` de orden |
| POST `/imports` (multipart: `file`, `channel`) | Admin, Analyst | CSV `fecha,descripcion,monto` → `{matched,unmatched,invalid}`. 409 si el archivo ya se importó |
| GET `/imports` | todos | `[{at,channel,fileName,lines,matched,invalid}]` |
| GET `/metrics` | todos | ver abajo |
| GET `/rules` | todos | `{auto,agent,tolerance,days}` |
| PUT `/rules` | Admin | mismo cuerpo |
| GET `/users` | Admin | `[{name,email,role}]` |
| GET `/audit?page=1` | Admin, Auditor | `{items:[{at,actor,action}],total}` |
| GET `/orders/export` | todos | CSV |

`GET /dashboard`:
```json
{ "merchant":"Tienda Norte", "period":"2026-12",
  "kpis":{"matchedPct":81,"matchedAuto":58,"matchedHuman":0,"received":7465.75,"unexplained":1673.25,"pending":14,"oldestDays":22},
  "daily":[{"date":"2026-12-01","amount":120.5}],
  "reconciliation":{"sold":0,"missing":0,"shortfall":0,"duplicates":0,"unknown":0,"received":0},
  "attention":[{"order":{},"suggestion":"texto"}],
  "channels":[{"name":"Banco A","matched":7,"total":8}],
  "activity":[{"at":"...","actor":"...","action":"..."}] }
```
`GET /metrics`:
```json
{ "weekly":[{"label":"1 al 7","matchedPct":79}],
  "causes":[{"status":"Review","count":7}],
  "outcomes":{"matched":58,"review":9,"problems":5},
  "byType":[{"type":"Gateway","amount":0}],
  "aging":[{"label":"0 a 2 días","count":1}],
  "agent":{"approvalWeekly":[{"label":"1 al 7","pct":71}],"costDaily":[{"date":"2026-12-17","cost":0.0008}],"monthCost":0.02,"calls":12} }
```
