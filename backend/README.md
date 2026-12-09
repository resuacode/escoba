# Backend de ranking (Cloudflare Worker + D1)

Worker gratuito que guarda el ELO de Escoba por **identificador anónimo** (un GUID aleatorio por dispositivo,
sin cuentas ni datos personales), cierra las partidas por **consenso** entre los informes de los jugadores y
sirve la lista de **baneos**. El cálculo del ELO es el mismo que el de `Core/Rating/EloCalculator.cs`.

## Qué hace y qué no

- El servidor calcula el ELO con **sus** niveles guardados, nunca con los que declaren los clientes.
- Una partida puntúa cuando informan **todos los humanos que siguen en ella** y sus informes coinciden. Quien se
  fue no informa: lo declaran los demás (campo `abandoned`).
- El secreto del dispositivo (`X-Player-Secret`) se asocia al identificador la primera vez que se ve, así nadie
  puede informar en nombre de otro.
- **No** detecta colusión (dos jugadores que se pasan victorias) ni jugadores que reinician su identificador.
  Sin servidor de juego propio es el límite razonable; los baneos remotos se hacen por hash del identificador.

## API

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/v1/health` | Comprobación. |
| GET | `/v1/ratings?ids=a,b` | Nivel y partidas de hasta 4 jugadores (1000 y 0 si no existen). |
| GET | `/v1/bans` | `{ "hashes": [...] }`: SHA-256 de los identificadores baneados. |
| POST | `/v1/players/register` | Fija el secreto del dispositivo para un identificador (el juego lo llama al arrancar, antes de compartir el identificador). |
| POST | `/v1/matches/report` | Informe de una partida (ver `src/report.js`). 200 `finalized`/`unrated`, 202 `pending`, 409 `disputed`. |

## Puesta en marcha (una sola vez)

1. Crea una cuenta gratuita en <https://dash.cloudflare.com/sign-up> (no pide tarjeta).
2. Instala [Node.js LTS](https://nodejs.org/) y, dentro de `backend/`, ejecuta `npm install`.
3. `npx wrangler login` (abre el navegador para autorizar).
4. `npx wrangler d1 create escoba-ratings`: imprime un `database_id`; pégalo en `wrangler.toml`.
5. `npx wrangler d1 execute escoba-ratings --remote --file=schema.sql` crea las tablas.
6. `npx wrangler deploy` publica el Worker y muestra su URL (`https://escoba-ratings.<tu-subdominio>.workers.dev`).
7. Comprueba `https://…workers.dev/v1/health` en el navegador: debe responder `{"ok":true}`.
8. En Unity, pega esa URL en el campo **Rating Backend Url** del asset `GameSettings` y vuelve a generar la web.

Pruebas locales de la lógica (sin cuenta): `npm test` (o `node --test test/`).
Probar el Worker en local con una base D1 de pruebas: `npx wrangler d1 execute escoba-ratings --local --file=schema.sql`
y `npx wrangler dev`.

## Baneos

Se banea por identificador de jugador (32 caracteres hexadecimales; se ve en la tabla `players`). En la base solo se
guarda su SHA-256, el mismo hash que calculan el Worker y el juego. Desde `backend/`:

```sh
npm run ban -- 0123456789abcdef0123456789abcdef "motivo"   # banea
npm run unban -- 0123456789abcdef0123456789abcdef          # levanta el baneo
```

Efectos:
- **Cliente:** descarga `/v1/bans` al arrancar y no deja crear ni unirse a salas online (aviso «acceso suspendido»).
- **Host:** rechaza con el mismo aviso a un baneado que intente entrar en su sala.
- **Backend:** un baneado no puede informar, y una partida con un baneado entre los humanos no puntúa para nadie.

Límite: el identificador es anónimo y vive en el dispositivo, así que quien borre los datos del navegador obtiene uno
nuevo. El baneo frena el uso casual, no a un infractor decidido.

## Límites del plan gratuito

Cloudflare Workers admite del orden de 100 000 peticiones al día y D1 tiene topes diarios de lectura/escritura;
una partida de 2 jugadores usa unas 4-6 peticiones. Comprueba los límites vigentes en el panel de Cloudflare.
Si se superan, el backend deja de responder y el juego sigue funcionando con el ELO local.
