# Cuadra: conciliación de pagos

Fecha: 2026-12-23. Referencia visual: `docs/maqueta.html` con el tema azul eléctrico y logo "Encaje".

## Por qué
Un comercio vende por varios canales y el dinero que llega no coincide con lo vendido. Cuadra cruza órdenes
con movimientos de pasarelas y bancos, y explica cada diferencia. Proyecto de portafolio: datos 100% inventados.

## No es
Contabilidad, ni conciliación contable de saldos, ni mueve dinero.

## Enfoques considerados
1. **Monolito con arquitectura limpia (elegido).** Capas claras, un solo despliegue.
2. Vertical slices: menos ceremonia, luce menos la separación en capas.
3. Microservicios: sobreingeniería.

## Arquitectura
- `Cuadra.Domain`: entidades, Jaro-Winkler, puntaje y estados. Sin dependencias.
- `Cuadra.Application`: casos de uso e interfaces.
- `Cuadra.Infrastructure`: EF Core + Npgsql, lectura de CSV, OpenAI, semilla.
- `Cuadra.Api`: endpoints, JWT, métricas y el `BackgroundService` del agente.
- `web/`: Angular 21, componentes standalone y signals.

El agente corre como servicio en segundo plano dentro de la API (sin proyecto Worker aparte: un solo proceso basta).

## Seguridad
- JWT con roles `Admin`, `Analyst`, `Auditor`. Admin de plataforma queda fuera de v1.
- **RLS** en todas las tablas con `merchant_id`. La app se conecta con un rol sin privilegios; el comercio sale
  del token y se fija con `set_config('app.merchant_id', ..)` por conexión.
- Auditoría: el rol de la app solo tiene INSERT y SELECT sobre `audit_entries`.
- Secretos en `.env` (fuera de git). Contraseñas con `PasswordHasher` de ASP.NET Identity.

## Cruce
Puntaje = referencia exacta y mismo monto → 1. Si no: 0.45 monto + 0.35 nombre (Jaro-Winkler) + 0.20 fecha.
`>= auto` cuadra solo; `>= agente` queda por revisar; menos, sin cruce. Umbrales editables por comercio.

Incluido en v1: lotes (un depósito paga varias órdenes), cruce manual, antigüedad, motivo al rechazar o ajustar,
rechazo de archivo repetido (hash SHA-256) y de línea repetida.

## Agente
Modelo configurable (`OPENAI_MODEL`). Recibe la orden, los candidatos y las señales; devuelve JSON con
recomendación, explicación y confianza. **Solo propone.** Nunca aprueba ni mueve dinero. Los textos del banco
son datos no confiables: van delimitados y la salida se valida. Sin API key, el sistema funciona y lo indica.
Se guardan tokens y costo por llamada, con tope de llamadas por día (`AGENT_DAILY_LIMIT`).

## Operación
`docker compose up`: db, api, web, prometheus, grafana. SonarQube en el perfil `quality`.
Pruebas: xUnit para dominio; integración contra Postgres real para probar que un comercio no ve datos de otro.

## Fuera de v1
Doble aprobación, cierre de periodo, saldos inicial y final, asignación de excepciones, MFA, webhooks reales de pasarela.
