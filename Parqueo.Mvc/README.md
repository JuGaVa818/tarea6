# Monitoreo MVC de parqueos

Aplicación ASP.NET Core MVC que consulta directamente los repositorios del
parqueo y escucha las notificaciones SignalR de Parqueo.Api. Las consultas de
monitoreo usan PostgreSQL; el catálogo de automóviles usa JSON.

## Fuentes de datos y repositorios

`Storage` en `appsettings.json` selecciona el repositorio de cada entidad:

```json
"Storage": {
  "Automoviles": "json",
  "Parqueos": "postgres",
  "Ingresos": "postgres"
}
```

Los valores permitidos son `json` y `postgres`. MVC inyecta
`IAutomovilRepository`, `IParqueoRepository` e
`IIngresoAutomovilRepository`; sus implementaciones realizan las consultas.
Con la configuración predeterminada, `/automoviles` busca en `automoviles.json`,
mientras el monitoreo consulta `PRQ_Parqueo` y
`PRQ_Ingreso_Automoviles` en PostgreSQL. Mantenga parqueos e ingresos en la
misma fuente para que los identificadores relacionados coincidan.

## Esquema de usuarios y roles

El MVC incluye un contexto de ASP.NET Core Identity para persistir usuarios,
roles y su relación en PostgreSQL. Identity almacena contraseñas como hashes,
no como texto plano. La migración crea las tablas `AspNetUsers`, `AspNetRoles`
y `AspNetUserRoles`, además de las tablas auxiliares de claims, logins y tokens.
La cuenta de Google se vincula a un usuario local de Identity; las cuentas nuevas
reciben uno de los perfiles `Read-only`, `Cajero` o `Administrador`.

Después de configurar `ConnectionStrings:Parqueo` en User Secrets del proyecto
`Parqueo.Api`, aplica la migración desde la raíz:

```powershell
dotnet ef database update --project Parqueo.Mvc\Parqueo.Mvc.csproj --startup-project Parqueo.Mvc\Parqueo.Mvc.csproj --context ParqueoIdentityDbContext
```

La migración solo administra las tablas de Identity; no modifica las tablas
`PRQ_*`.

## Inicio de sesión con Google

Registre una aplicación OAuth 2.0 en Google Cloud Console y configure como URI
de redirección autorizada:

```text
http://localhost:5180/signin-google
```

Guarde el Client ID y el Client Secret fuera del repositorio:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "<client-id>" --project Parqueo.Mvc\Parqueo.Mvc.csproj
dotnet user-secrets set "Authentication:Google:ClientSecret" "<client-secret>" --project Parqueo.Mvc\Parqueo.Mvc.csproj
```

El inicio de sesión con Google crea o vincula el usuario local. Por defecto
recibe el perfil `Read-only`; los correos autorizados pueden recibir `Cajero` o
`Administrador`. Configure las listas localmente, sin guardarlas en Git:

```powershell
dotnet user-secrets set "Authentication:Google:AdministratorEmails:0" "admin@example.com" --project Parqueo.Mvc\Parqueo.Mvc.csproj
dotnet user-secrets set "Authentication:Google:CashierEmails:0" "cajero@example.com" --project Parqueo.Mvc\Parqueo.Mvc.csproj
```

Para registrar más correos, agregue índices sucesivos (`:1`, `:2`, etc.). Si
un correo aparece en ambas listas, prevalece `Administrador`. En cada inicio de
sesión se sincroniza el perfil con estas listas: retirar un correo de una lista
privilegiada lo devuelve a `Read-only` salvo que figure en la otra. Configure
también la URI HTTPS correspondiente al publicar la aplicación. Los cambios de
perfil aplican en el siguiente inicio de sesión y las sesiones expiran en ocho
horas.

El monitoreo y las rutas de consulta son públicas y de solo lectura. Los
endpoints `POST /api/ingresos` y `PUT /api/ingresos/{consecutivo}/salida`
requieren una sesión autenticada con perfil `Cajero` o `Administrador`; los
usuarios `Read-only` no pueden modificar ingresos. MVC y API validan la misma
cookie y usan la misma llave de ASP.NET Core Data Protection. En Windows las
llaves se protegen con DPAPI y se guardan por defecto en
`%LOCALAPPDATA%\Parqueo\DataProtection`. Si ambos procesos corren en hosts
diferentes, configure `DataProtection:KeyDirectory` con almacenamiento
persistente compartido y protección de llaves equivalente.

## Iniciar localmente

Configure `ConnectionStrings:Parqueo` en User Secrets del proyecto `Parqueo.Api`
como se indica en su README. Inicie API y MVC en terminales separadas desde la raíz del repositorio:

```powershell
dotnet run --project Parqueo.Api\Parqueo.Api.csproj --urls http://localhost:5098
dotnet run --project Parqueo.Mvc\Parqueo.Mvc.csproj --urls http://localhost:5180
```

Abra `http://localhost:5180`. Si la API SignalR está en otra dirección, ajuste
`ParqueoApi:HubUrl` en `appsettings.json`, y autorice el origen MVC en
`Cors:MvcOrigins` de la API.

## Uso y actualización en tiempo real

Seleccione provincia, parqueo, fecha y entradas o salidas. **Consultar** muestra
cuatro gráficas de líneas: total, sedán, 4x4 y otros. Cada desglose se presenta
junto con la serie total para permitir compararlos. Las categorías de tipo se
clasifican con base en el valor de `PRQ_Automoviles.tipo`; los tipos distintos
de sedán y 4x4 se agrupan como otros.

Al consultar el día actual, el navegador se une por SignalR al grupo del parqueo.
Cuando Parqueo.Api registra un ingreso o una salida, notifica el movimiento y el
panel vuelve a consultar automáticamente las estadísticas correspondientes.
