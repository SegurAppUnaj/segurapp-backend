# SegurAPP - Backend API

> **API RESTful de Alta Disponibilidad para el Sistema de Protección y Alertas de Emergencia SegurAPP**  
> Desarrollado con **.NET 10**, **ASP.NET Core Web API**, **Entity Framework Core** y **PostgreSQL**.

---

## 📋 Descripción General

El backend de **SegurAPP** proporciona la infraestructura crítica y segura para la gestión de usuarios, palabras clave de auxilio, contactos de emergencia, zonas seguras y despacho de alertas en tiempo real con soporte offline e idempotencia.

---

## 🚀 Pilares y Mejoras Implementadas

### 1. Alertas en Tiempo Real (Integración con Supabase Realtime)
- **Decisión Arquitectónica**: Para garantizar alta disponibilidad sin depender de servidores que se suspenden por inactividad (como planes gratuitos de Render que interrumpen WebSockets de SignalR), el backend persiste las alertas en la tabla `AlertHistories` de **PostgreSQL**.
- **Transmisión Inmediata**: La base de datos emite eventos automáticos mediante *Change Data Capture* (CDC) hacia **Supabase Realtime**, notificando instantáneamente a los contactos conectados por WebSocket sin necesidad de recargar pantallas.

### 2. Modo Silencioso de Alerta (`isSilent`)
- Inclusión del campo booleano `IsSilent` en la entidad `AlertHistory` y en el DTO `CreateAlertRequest`.
- Permite registrar alertas discretas para situaciones críticas (ej: violencia doméstica o asalto), omitiendo notificaciones sonoras, vibración o llamadas estridentes en el dispositivo emisor.
- Registro histórico diferenciado en la base de datos con migración `AddIsSilentToAlertHistory`.

### 3. Historial de Alertas con Georreferenciación
- Almacenamiento preciso de coordenadas GPS (`UserLat`, `UserLng`) en cada disparo de alerta.
- Endpoint `GET /api/alerts` con proyección completa de datos geográficos, fecha, estado de resolución (`IsResolved`, `ResolvedAt`) y modalidad silenciosa para renderizado directo en mapas interactivos.

### 4. Notificación a Múltiples Contactos de Emergencia
- Modificación en `AlertsController.cs` para procesar y despachar la alerta a **todos los contactos de emergencia activos** del usuario de forma simultánea, y no únicamente al contacto vinculado a una palabra clave.
- Mismo comportamiento en la resolución de alertas (`POST /api/alerts/{id}/resolve` y `resolve-latest`), informando a todos los contactos que el usuario ya está a salvo.

### 5. Modo Offline con Idempotencia Garantizada (`ClientAlertId`)
- Recepción del parámetro `ClientAlertId` (UUID v4 generado en el frontend).
- Índice de base de datos `IX_AlertHistories_UserId_ClientAlertId`.
- Si una alerta fue encolada sin internet y se reenvía varias veces al restablecer la conexión, el backend devuelve el registro existente de forma idempotente (`HTTP 200 isDuplicate: true`) sin generar duplicados.
- Migración aplicada: `AddClientAlertIdToAlertHistory`.

---

## 🗺️ Módulos Adicionales Desarrollados

### 6. Módulo de Zonas Seguras (Safe Zones)
- **Entidad `SafeZone.cs`**: Almacena `Id`, `UserId`, `Name`, `Address`, `StreetNumber`, `City`, `State`, `AdditionalReference`, `Latitude`, `Longitude`, `RadiusMeters` y `CreatedAt`.
- **Controlador REST ([`SafeZonesController.cs`](./SegurAppApi/Controllers/SafeZonesController.cs))**:
  - `GET /api/safezones`: Listado de zonas del usuario autenticado.
  - `GET /api/safezones/{id}`: Detalle de zona con validación de propiedad.
  - `POST /api/safezones`: Registro de zona con validación obligatoria de coordenadas.
  - `PUT /api/safezones/{id}`: Actualización completa.
  - `DELETE /api/safezones/{id}`: Eliminación de zona.
- Migración aplicada: `AddSafeZonesTable`.

### 7. Geocodificación Centralizada y Detección Topológica de Esquinas
- **Controlador ([`GeocodingController.cs`](./SegurAppApi/Controllers/GeocodingController.cs))**:
  - **`GET /api/geocoding/search?q={texto}`**: Búsqueda con autocompletado para Argentina a través de Photon Komoot (OpenStreetMap) con caché en memoria de 12 horas, eludiendo los límites 429 de Nominatim.
  - **`GET /api/geocoding/reverse?lat={lat}&lon={lon}`**: Geocodificación inversa de alta precisión.
  - **Cálculo Topológico de Esquinas (`QueryCornerIntersectionAsync`)**: Inspecciona los nodos de intersección de la red vial en OpenStreetMap para identificar la calle principal y la calle transversal más próxima (ej: *`Avenida Antártida Argentina y Calle 354, Ranelagh`*).
  - Soporte de contingencia con catálogo local de Gran Buenos Aires.

---

## 🛠️ Requisitos y Tecnologías

- **.NET SDK**: 10.0
- **Base de Datos**: PostgreSQL 16+
- **Entity Framework Core**: 10.0 (Npgsql.EntityFrameworkCore.PostgreSQL)
- **Autenticación**: JWT Bearer Tokens
- **Documentación API**: Swagger / OpenAPI

---

## ⚙️ Configuración y Ejecución

### 1. Variables de Configuración (`appsettings.json` o Variables de Entorno)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=segurapp_db;Username=postgres;Password=tu_password"
  },
  "JwtSettings": {
    "SecretKey": "TuClaveSecretaSuperSeguraParaFirmarLosTokensJWT...",
    "Issuer": "SegurAppApi",
    "Audience": "SegurAppFront",
    "ExpirationInMinutes": 43200
  }
}
```

### 2. Aplicar Migraciones de Base de Datos
```bash
dotnet ef database update --project .\SegurAppApi
```

### 3. Iniciar el Servidor
```bash
dotnet run --project .\SegurAppApi --launch-profile http
```
El servidor quedará disponible en: `http://localhost:5093` (Swagger en `http://localhost:5093/swagger`).

---

## 🧪 Pruebas y Calidad
```bash
dotnet build
```
Todas las migraciones, controladores y endpoints han sido validados con éxito.

