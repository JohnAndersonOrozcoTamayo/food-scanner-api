# Guía de Deploy

## Railway

### Pasos para deploy en Railway:

1. **Crear cuenta y proyecto:**
   - Ve a [railway.app](https://railway.app)
   - Crea una cuenta o inicia sesión
   - Crea un nuevo proyecto

2. **Conectar repositorio:**
   - Haz clic en "New" → "GitHub Repo"
   - Selecciona tu repositorio
   - Railway detectará automáticamente el `railway.json`

3. **Configurar PostgreSQL:**
   - En el dashboard, haz clic en "New" → "Database" → "PostgreSQL"
   - Railway creará automáticamente la base de datos
   - Copia la connection string

4. **Configurar variables de entorno:**
   - Ve a la pestaña "Variables"
   - Agrega las siguientes variables:
     ```
     CONNECTIONSTRINGS__POSTGRESQL=<tu-connection-string>
     SUPABASE__URL=https://your-project.supabase.co
     SUPABASE__ANONKEY=your-anon-key
     SUPABASE__JWTSECRET=your-jwt-secret
     GROK__APIKEY=your-grok-api-key
     GROK__APIURL=https://api.x.ai/v1/chat/completions
     TESSERACT__DATAPATH=./tessdata
     TESSERACT__LANGUAGE=spa+eng
     ```

5. **Deploy:**
   - Railway hará deploy automáticamente cuando hagas push
   - O haz clic en "Deploy" manualmente

## Fly.io

### Pasos para deploy en Fly.io:

1. **Instalar Fly CLI:**
   ```bash
   # Windows (PowerShell)
   iwr https://fly.io/install.ps1 -useb | iex
   
   # macOS/Linux
   curl -L https://fly.io/install.sh | sh
   ```

2. **Login:**
   ```bash
   fly auth login
   ```

3. **Crear app (si no existe):**
   ```bash
   fly apps create food-scanner-api
   ```

4. **Configurar secrets:**
   ```bash
   fly secrets set CONNECTIONSTRINGS__POSTGRESQL="Host=...;Database=...;Username=...;Password=..."
   fly secrets set SUPABASE__URL="https://your-project.supabase.co"
   fly secrets set SUPABASE__ANONKEY="your-anon-key"
   fly secrets set SUPABASE__JWTSECRET="your-jwt-secret"
   fly secrets set GROK__APIKEY="your-grok-api-key"
   fly secrets set GROK__APIURL="https://api.x.ai/v1/chat/completions"
   fly secrets set TESSERACT__DATAPATH="./tessdata"
   fly secrets set TESSERACT__LANGUAGE="spa+eng"
   ```

5. **Configurar PostgreSQL:**
   ```bash
   fly postgres create --name food-scanner-db
   fly postgres attach food-scanner-db -a food-scanner-api
   ```

6. **Deploy:**
   ```bash
   fly deploy
   ```

7. **Ver logs:**
   ```bash
   fly logs
   ```

## Obtener JWT Secret de Supabase

El JWT Secret de Supabase se encuentra en:
1. Ve a tu proyecto en [supabase.com](https://supabase.com)
2. Settings → API
3. Copia el "JWT Secret" (no el "anon key")

## Notas importantes

- **Tesseract Data:** En producción, los datos de Tesseract se instalan automáticamente en el Dockerfile. Si necesitas otros idiomas, modifica el Dockerfile.

- **Memoria:** El proyecto está optimizado para 256 MB RAM. Si experimentas problemas, considera aumentar a 512 MB en Fly.io.

- **Migraciones:** Las migraciones se aplican automáticamente al iniciar la aplicación.

- **Health Check:** Puedes agregar un endpoint de health check si lo necesitas:
   ```csharp
   app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
   ```


