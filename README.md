# MarketGo Backend

API REST de MarketGo desarrollada con **ASP.NET Core 10**, **Entity Framework Core 10** y **MySQL 8**. El código sigue Domain-Driven Design (DDD), separa comandos y consultas por bounded context y usa JWT para proteger las operaciones de negocio.

- Backend publicado: https://marketgo-backend.vercel.app/
- Frontend: https://front-end-tan-kappa-94.vercel.app/
- Landing page: https://landing-page-acme-758f.vercel.app/
- Repositorio: https://github.com/Market-Labs/backend

## Tecnologías y requisitos

| Componente | Uso |
| --- | --- |
| .NET SDK 10 | Compilar y ejecutar la API |
| ASP.NET Core | Controladores REST y Scalar |
| EF Core + MySql.EntityFrameworkCore | Persistencia y migraciones de MySQL |
| JWT + BCrypt | Autenticación y contraseñas |

Para la evaluación con la base compartida se necesita conexión a Internet y **.NET SDK 10**. No hace falta instalar MySQL Server en la computadora del evaluador: la base está en Enzonic. Los comandos siguientes están escritos para **PowerShell**, incluida la terminal de Rider.

## Inicio rápido en Rider

1. Clona el repositorio y abre la solución `marketgo-backend.sln` en Rider. En su terminal:

   ```powershell
   git clone https://github.com/Market-Labs/backend.git marketgo-backend
   cd marketgo-backend
   dotnet --version
   ```

   `dotnet --version` debe mostrar **10.x**. Si muestra 8.x, instala o selecciona el SDK 10 antes de continuar.

2. En **la misma terminal**, configura la base de evaluación y una clave JWT local:

   ```powershell
   $env:ConnectionStrings__DefaultConnection = 'Server=marketgo-sql-8t32nr.db.enzonic.com;Port=3306;Database=main;User=u_tqm3lqtnsl.marketgo-sql-8t32nr;Password=taJkFn8Tak2d2QneiVN7tAppU3FuMEhb;SslMode=Required'
   $env:TokenSettings__Secret = ([guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N'))
   ```

   El segundo comando genera automáticamente la clave JWT local; no tienes que crearla ni escribirla. Si abres una terminal nueva, vuelve a copiar los dos comandos de este paso antes de iniciar la API.

3. Restaura dependencias y ejecuta el perfil HTTP de desarrollo:

   ```powershell
   dotnet restore .\marketgo-backend.sln
   dotnet run --project .\marketgo-backend\marketgo-backend.csproj --launch-profile http
   ```

4. Cuando la terminal muestre `Now listening on: http://localhost:5262`, abre:

   - Scalar: http://localhost:5262/scalar/v1
   - Health: http://localhost:5262/api/v1/health

   La raíz `http://localhost:5262/` no tiene página y puede responder **404**; usa Scalar. Detén la API con `Ctrl+C`.

### Comprobación en Scalar: registro y producto

Ejecuta la **API en tu computadora** y abre Scalar en http://localhost:5262/scalar/v1. Solo la API y Scalar funcionan en `localhost`: la variable `ConnectionStrings__DefaultConnection` del paso 2 hace que todas las operaciones de datos se conecten a **MySQL remoto de Enzonic**. No se inicia ni se utiliza un servidor MySQL local.

1. Selecciona `POST /api/v1/auth/sign-up` y envía este cuerpo JSON. Usa un correo que todavía no esté registrado:

   ```json
   {
     "fullName": "Jhon Doe",
     "email": "jhon.doe@example.com",
     "password": "Prueba12345",
     "organizationName": "Minimarket Ejemplo",
     "accountType": "minimarket",
     "acceptedTerms": true
   }
   ```

   También puedes usar `"supplier"` como `accountType`. La contraseña debe tener entre 8 y 128 caracteres. Una respuesta **201 Created** incluye `token` y `user`: el backend comprobó el correo y guardó la cuenta en MySQL. Conserva el `token` y el `user.organizationId` de la respuesta. Si el correo ya existe, elige otro; no repitas el registro con el mismo correo.

2. En la autenticación Bearer de Scalar, pega el `token` recibido. Scalar lo enviará en la cabecera `Authorization: Bearer <token>` de las siguientes peticiones protegidas.

3. Selecciona `POST /api/v1/products` y envía:

   ```json
   {
     "name": "Manzanas orgánicas de prueba",
     "category": "Frutas",
     "description": "Producto creado para comprobar la persistencia.",
     "expirationDate": "2027-12-31",
     "quantity": 10,
     "price": 5.50,
     "supplierId": null
   }
   ```

   Una respuesta **201 Created** devuelve el producto con su ID. El backend también crea un lote inicial de 10 unidades para la organización recién registrada.

4. Comprueba la lectura con `GET /api/v1/products` y `GET /api/v1/minimarkets/{organizationId}/inventory`, reemplazando `{organizationId}` por el valor del registro. El producto y su lote deben aparecer. Si registraste una cuenta de proveedor, usa `GET /api/v1/suppliers/{organizationId}/inventory` para los lotes.

El registro, la creación y la consulta verifican que esta API **escribe y lee en MySQL de Enzonic** mediante `ConnectionStrings__DefaultConnection`. La ruta `/api/v1/health` solo comprueba que la API responde: no consulta la base. En el plan gratuito, Enzonic puede suspender MySQL tras cinco minutos sin conexiones; la primera operación que consulta la base la activa y puede tardar más.

## Estructura del proyecto

```text
marketgo-backend.sln
Dockerfile.vercel
marketgo-backend/
├── Program.cs                  # Registro de servicios y pipeline HTTP
├── appsettings*.json           # Configuración común y por entorno
├── Migrations/                # Evolución del esquema EF Core
├── Iam/                       # Registro, usuarios y JWT
├── Profiles/                  # Perfiles y contactos de clientes
├── Suppliers/                 # Directorio de proveedores
├── Products/                  # Catálogo de productos
├── Inventory/                 # Existencias, lotes, mermas y donaciones
├── Requisition/               # Solicitudes de abastecimiento
├── Procurements/              # Órdenes y recepción
├── Conservation/              # Monitoreo de condiciones
├── Communication/             # Mensajes y alertas
├── Dashboard/                 # Indicadores operativos
├── Analytics/                 # Resúmenes e informes
└── Shared/                    # Infraestructura y conceptos compartidos
```

Cada bounded context conserva las carpetas `Application`, `Domain`, `Infrastructure`, `Interfaces` y `Resources`. `Domain` contiene las reglas y agregados; `Application`, los casos de uso y fachadas ACL; `Infrastructure`, persistencia y adaptadores; `Interfaces`, controladores y DTO REST; `Resources`, textos y recursos propios del contexto. `Shared` contiene el `AppDbContext`, repositorios base, unidad de trabajo, auditoría y manejo común de errores.

## Configuración por entorno

| Origen | Función |
| --- | --- |
| `appsettings.json` | Valores comunes, emisor/audiencia JWT y opciones base |
| `appsettings.Development.json` | Logging y CORS para frontends locales |
| `appsettings.Production.json` | Logging y CORS del frontend publicado |
| Variables de entorno | Cadena de MySQL y secreto JWT usados al ejecutar |

ASP.NET Core combina estos orígenes de configuración. `ASPNETCORE_ENVIRONMENT=Development` activa Scalar; el perfil `http` ya lo establece. En Vercel se usa `Production`. El backend lee `ConnectionStrings__DefaultConnection` y `TokenSettings__Secret`; no utiliza las variables `DATABASE_URL`, `JWT_SECRET` ni `SPRING_PROFILES_ACTIVE` del proyecto Java de referencia.

## API y flujos principales

| Contexto | Rutas de referencia |
| --- | --- |
| IAM | `POST /api/v1/auth/sign-up`, `POST /api/v1/auth/sign-in`, `GET /api/v1/auth/me` |
| Profiles | `/api/v1/profiles`; contactos propios del proveedor en `/api/v1/suppliers/{organizationId}/clients` |
| Suppliers | `/api/v1/suppliers` para el directorio del minimarket |
| Products | `/api/v1/products` y `/api/v1/suppliers/{organizationId}/products` |
| Inventory | `/api/v1/{minimarkets|suppliers}/{organizationId}/inventory` y `/waste`; `/donations` para minimarkets |
| Requisition | `/api/v1/{minimarkets|suppliers}/{organizationId}/requisitions` |
| Procurements | `/api/v1/{minimarkets|suppliers}/{organizationId}/purchase-orders` |
| Conservation | `/api/v1/{minimarkets|suppliers}/{organizationId}/conservation/monitoring` |
| Communication | `/api/v1/{minimarkets|suppliers}/{organizationId}/communication/messages` y `/alerts` |
| Dashboard y Analytics | `/api/v1/{minimarkets|suppliers}/{organizationId}/dashboard` y `/analytics` |

Las rutas de negocio requieren JWT. Un minimarket vincula una organización proveedora usando `supplierOrganizationId`, crea una solicitud y el proveedor puede generar una orden. Al aceptar la recepción, el minimarket envía lotes, vencimientos y cantidades; el backend registra movimientos y actualiza inventario en una transacción. Cada organización accede solamente a sus recursos privados.

## Compilación y comprobación

Desde la raíz del repositorio:

```powershell
dotnet build .\marketgo-backend.sln
```

La ruta `/api/v1/health` indica que el proceso responde. Para comprobar MySQL desde la API, sigue la sección **Comprobación en Scalar: registro y producto**.

## Resolución rápida de problemas

| Resultado | Revisión |
| --- | --- |
| `NETSDK1045` | `dotnet --version` debe mostrar SDK 10.x |
| `/` responde 404 | Abre `/scalar/v1` en Development |
| API responde 503 | Falta `ConnectionStrings__DefaultConnection` en la terminal que ejecuta la API |
| API responde 401 | Regístrate y usa el `token` recibido en la autenticación Bearer de Scalar |
| API responde 403 | Comprueba el tipo de cuenta y que el `organizationId` de la ruta sea el del usuario |
| Error de conexión MySQL | Comprueba host, puerto, usuario completo, base `main`, contraseña y SSL Required |



==================================

# Inicio rápido del backend MarketGo en macOS

## 1. Verificar la versión de .NET

Desde la terminal de Rider, ejecuta:

```bash
dotnet --version
```

Debe aparecer una versión `10.x.x`.

## 2. Configurar la conexión a Enzonic

En macOS, utiliza `export` en lugar de `$env:`.

```bash
export ConnectionStrings__DefaultConnection='Server=marketgo-sql-8t32nr.db.enzonic.com;Port=3306;Database=main;User=u_tqm3lqtnsl.marketgo-sql-8t32nr;Password=TU_PASSWORD;SslMode=Required'
```

Reemplaza `TU_PASSWORD` por la contraseña de Enzonic.

Luego, genera automáticamente la clave JWT:

```bash
export TokenSettings__Secret="$(openssl rand -hex 32)"
```

## 3. Restaurar las dependencias

```bash
dotnet restore ./marketgo-backend.sln
```

## 4. Ejecutar el backend

```bash
dotnet run --project ./marketgo-backend/marketgo-backend.csproj --launch-profile http
```

Debería aparecer:

```plaintext
Now listening on: http://localhost:5262
Application started.
```

## 5. Ingresar al backend

| Servicio | Enlace |
| --- | --- |
| Scalar | [Abrir Scalar](http://localhost:5262/scalar/v1) |
| Health | [Verificar estado del backend](http://localhost:5262/api/v1/health) |
| Enzonic | [Administrar base de datos](https://databases.enzonic.com/databases/01m7cr20728r84jnh69x8t32nr) |

## 6. Verificar la conexión con Enzonic

Si la API inicia, pero no puedes consultar productos o
registrar usuarios, comprueba la conectividad con el
servidor MySQL remoto:

```bash
nc -vz marketgo-sql-8t32nr.db.enzonic.com 3306
```

## 7. Diferencias entre Windows y macOS

| Windows (PowerShell) | macOS (Bash/zsh) |
| --- | --- |
| `$env:VARIABLE = 'valor'` | `export VARIABLE='valor'` |
| `.\marketgo-backend` | `./marketgo-backend` |
| `[guid]::NewGuid()` | `openssl rand -hex 32` |

## 8. Consideraciones importantes

- Ejecutar todos los comandos desde la raíz del repositorio.
- Utilizar la misma terminal durante todo el procedimiento.
- Si se abre una nueva terminal, volver a configurar las
  variables de entorno del paso 2.
- No es necesario instalar un servidor MySQL local.
- Enzonic aloja la base de datos MySQL remota.
- El backend C# y Scalar se ejecutan localmente.
- La ruta raíz `http://localhost:5262/` puede devolver 404.
- No publicar las credenciales de Enzonic en GitHub.
- Cambiar la contraseña si ha sido expuesta.
- Para detener el backend, presionar `Ctrl+C`.
  
