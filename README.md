# Food Scanner API

API .NET 8 Minimal API optimizada para hosting gratuito (Railway/Fly.io) que permite escanear etiquetas de productos alimenticios y analizar su contenido usando OCR y Grok-3.

## Características

- ✅ OCR con Tesseract para extraer texto de imágenes
- ✅ Análisis de ingredientes y alérgenos con Grok-3 API
- ✅ Autenticación JWT con Supabase
- ✅ PostgreSQL para persistencia
- ✅ Optimizado para 256 MB RAM
- ✅ Listo para deploy en Railway y Fly.io

## Requisitos

- .NET 8 SDK
- PostgreSQL (Supabase/Neon)
- Cuenta de Supabase para autenticación
- API Key de Grok-3 (x.ai)

## Configuración

1. Configura las variables de entorno o edita `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "PostgreSQL": "Host=...;Database=...;Username=...;Password=..."
  },
  "Supabase": {
    "Url": "https://your-project.supabase.co",
    "AnonKey": "your-anon-key",
    "JwtSecret": "your-jwt-secret"
  },
  "Grok": {
    "ApiKey": "your-grok-api-key",
    "ApiUrl": "https://api.x.ai/v1/chat/completions"
  }
}
```

## Endpoints

### POST /api/scan
Sube una imagen y extrae texto usando OCR.

**Headers:**
- `Authorization: Bearer <jwt-token>`

**Body:** `multipart/form-data`
- `image`: Archivo de imagen (max 10 MB)

**Response:**
```json
{
  "extractedText": "Texto extraído...",
  "scanId": "123"
}
```

### POST /api/analyze
Analiza texto extraído y devuelve información sobre riesgo, alérgenos, etc.

**Headers:**
- `Authorization: Bearer <jwt-token>`

**Body:**
```json
{
  "text": "Texto a analizar",
  "scanId": "123" // opcional
}
```

**Response:**
```json
{
  "riskLevel": "bajo|medio|alto",
  "allergens": ["alérgeno1", "alérgeno2"],
  "ingredients": ["ingrediente1", "ingrediente2"],
  "summary": "Resumen del análisis",
  "metadata": {}
}
```

### GET /api/history/{userId}
Obtiene el historial de escaneos del usuario.

**Headers:**
- `Authorization: Bearer <jwt-token>`

### POST /api/profile/restrictions
Actualiza las restricciones y alérgenos del usuario.

**Headers:**
- `Authorization: Bearer <jwt-token>`

**Body:**
```json
{
  "restrictions": ["vegetariano", "sin gluten"],
  "allergens": ["lactosa", "frutos secos"]
}
```

### GET /api/admin/ingredients
Obtiene la lista de ingredientes (requiere rol admin).

### POST /api/admin/ingredients
Crea un nuevo ingrediente (requiere rol admin).

## Deploy

### Railway

1. Conecta tu repositorio a Railway
2. Railway detectará automáticamente el `railway.json`
3. Configura las variables de entorno en el dashboard
4. Deploy automático

### Fly.io

1. Instala Fly CLI: `curl -L https://fly.io/install.sh | sh`
2. Login: `fly auth login`
3. Configura variables: `fly secrets set CONNECTIONSTRINGS__POSTGRESQL="..." GROK__APIKEY="..."`
4. Deploy: `fly deploy`

## Optimizaciones para 256 MB RAM

- ✅ PublishTrimmed para reducir tamaño
- ✅ PublishReadyToRun para mejor rendimiento
- ✅ PublishSingleFile para menor overhead
- ✅ Límites de conexiones y tamaño de request
- ✅ GC optimizado (Server GC habilitado)
- ✅ Migraciones automáticas al iniciar

## Notas

- Tesseract requiere datos de idioma. En producción, asegúrate de tener `tessdata` disponible o usa un volumen.
- Para producción, configura las variables de entorno en lugar de usar `appsettings.json`.
- El middleware JWT valida tokens de Supabase. Asegúrate de configurar correctamente el JWT secret.


