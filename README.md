# <img src="docs/logo.svg" width="32" alt=""> Cuadra

**Conciliación de pagos con un agente de IA que propone y una persona que decide.**

Un comercio vende por pasarelas, bancos y billeteras, y lo que llega no coincide con lo vendido: comisiones,
cobros duplicados, confirmaciones perdidas, pagos a nombre de terceros. Cuadra cruza órdenes con movimientos,
explica cada diferencia y deja las excepciones en una cola con auditoría.

![Inicio](docs/capturas/02-inicio.png)

## Qué hace

- **Cruce por reglas:** referencia, monto, fecha y nombre (Jaro-Winkler), con umbrales editables.
- **Excepciones:** sin dinero, cobro duplicado, webhook perdido, faltante, pagador distinto.
- **Cruce manual y por lote:** un depósito puede pagar varias órdenes.
- **Agente IA** con [Microsoft Agent Framework](https://github.com/microsoft/agent-framework): consulta movimientos e
  historial con herramientas de solo lectura y propone con explicación. Nunca aprueba ni mueve dinero.
- **Importación CSV** que rechaza archivos y líneas repetidas.
- **Roles** (admin, analista, auditor), auditoría de solo inserción y métricas.

## Arquitectura

```mermaid
flowchart LR
  W[Angular 21] -->|JWT| N[nginx] --> A[API ASP.NET Core 10]
  A -->|rol sin privilegios + RLS| P[(PostgreSQL 17)]
  A --> O[OpenAI]
  M[Prometheus] --> A
  G[Grafana] --> M
```

```
src/Cuadra.Domain          reglas de cruce, sin dependencias
src/Cuadra.Application     casos de uso y puertos
src/Cuadra.Infrastructure  EF Core, migraciones, agente, datos demo
src/Cuadra.Api             endpoints, JWT, worker del agente, métricas
web/                       Angular (standalone, signals, gráficas SVG propias)
```

## Seguridad

- **Row Level Security:** la API se conecta como `cuadra_app`; aunque el código olvide un filtro, PostgreSQL no
  entrega filas de otro comercio. Hay [una prueba](tests/Cuadra.IntegrationTests/ApiTests.cs) que lo demuestra.
- El comercio sale del token firmado, nunca de la petición.
- La tabla de auditoría no admite `UPDATE` ni `DELETE` para la aplicación.
- Contraseñas con hash, límite de intentos de login, cabeceras de seguridad y CSP, contenedores sin root.
- El texto que viene del banco se trata como dato no confiable en el prompt, y la respuesta del agente se valida.
- Tope diario de llamadas al agente y costo registrado por llamada.

## Cómo correrlo

Requiere Docker.

```bash
cp .env.example .env     # completa las contraseñas y, si quieres, OPENAI_API_KEY
docker compose up -d --build
```

| Servicio | URL |
|---|---|
| Aplicación | http://localhost:8080 |
| Grafana | http://localhost:3000 |
| Prometheus | http://localhost:9090 |
| SonarQube | `docker compose --profile quality up -d sonarqube`, http://localhost:9000 |

Usuarios demo (contraseña = `DEMO_PASSWORD`): `admin@norte.demo`, `analista@norte.demo`, `auditor@norte.demo`,
y `admin@sur.demo` para comprobar el aislamiento. Sin API key todo funciona, menos el agente.

El historial de decisiones y propuestas anteriores viene **sembrado** para que las gráficas tengan datos; las
propuestas marcadas con el nombre del modelo son llamadas reales.

## Resultados

Con los datos de demo (720 órdenes):

| Métrica | Valor |
|---|---|
| Órdenes conciliadas | 93% (620 por reglas, 52 con decisión humana) |
| Excepciones pendientes | 36 |

| Endpoint | p50 | p95 | Peticiones/s |
|---|---|---|---|
| Listado de órdenes | 12 ms | 20 ms | 707 |
| Métricas | 36 ms | 53 ms | 264 |
| Inicio (dashboard) | 61 ms | 299 ms | 105 |

Medido en local con 300 peticiones por endpoint, 10 a la vez, sin errores (PC de 12 hilos).

## Calidad

```bash
dotnet test                              # 11 unitarias y 5 de integración (Testcontainers)
cd web && npx ng test --watch=false      # 8 pruebas
```

SonarQube: quality gate aprobado, 0 bugs, 0 vulnerabilidades, 0% duplicación, 60.6% de cobertura en el backend.

## Capturas

| | |
|---|---|
| ![Transacciones](docs/capturas/05-transacciones.png) | ![Excepciones](docs/capturas/06-excepciones.png) |
| ![Agente](docs/capturas/07-detalle-con-agente.png) | ![Cruce por lote](docs/capturas/11-cruce-por-lote.png) |
| ![Métricas](docs/capturas/08-metricas.png) | ![Importar](docs/capturas/10-importar.png) |
| ![Usuarios y permisos](docs/capturas/13-usuarios-y-permisos.png) | ![Auditoría](docs/capturas/14-auditoria.png) |
| ![Grafana](docs/capturas/18-grafana.png) | ![SonarQube](docs/capturas/19-sonarqube.png) |

Todas en [`docs/capturas`](docs/capturas).
