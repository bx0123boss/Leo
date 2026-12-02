Guía de Instalación Manual de Cloudflare Tunnel (Despliegue por Cliente)
Versión del documento: 1.1
Escenario de aplicación: Sistema Jaegersoft Blazor, despliegue manual por cliente, usando Cloudflare Remotely-Managed Tunnel.
Objetivo: Crear un túnel independiente para cada cliente, asignar un dominio único y lograr acceso público HTTPS al http://localhost:7075 local, iniciando el túnel a través de la aplicación principal.

Requisitos Previos
La empresa cuenta con un dominio activo en Cloudflare (ej. jaeger-soft.com).

La computadora del cliente puede acceder a Internet normalmente, y el puerto de salida TCP/UDP 7844 no está bloqueado por el firewall.

La aplicación Blazor ya está ejecutándose o se ejecutará en la computadora del cliente, escuchando en http://localhost:7075 (se recomienda escuchar también en 0.0.0.0:7075).

Tener descargado cloudflared.exe (versión Windows amd64).

Fase 1: Crear el Túnel en el Panel de Cloudflare (Operación por cada cliente)
Paso 1: Crear un Remotely-Managed Tunnel
Iniciar sesión en Cloudflare Dashboard.

Ir a Networking → Tunnels.

Hacer clic en Create a tunnel.

Seleccionar Cloudflared como tipo de conector, hacer clic en Next.

Ingresar el nombre del túnel, formato sugerido: {nombre-cliente}-{InstallationId} (ej. restaurante-abc-A7F3D9C2).

Hacer clic en Save tunnel.

Paso 2: Obtener el Token
Después de crear el túnel, Cloudflare mostrará el comando de instalación. Copiar el Token (comienza con eyJ...). Este token es único para este cliente y túnel.

Paso 3: Configurar el Public Hostname (Enrutamiento)
En la página de detalles del túnel, ir a la pestaña Routes.

Hacer clic en Add route → Published application.

Completar:

Subdomain: El identificador deseado (ej. app1 o a7f3d9c2).

Domain: Seleccionar el dominio de la empresa (ej. jaeger-soft.com).

Service URL: http://localhost:7075

Hacer clic en Add route.

Verificar que el contador de Routes en el panel del túnel cambie de 0 a 1.

Fase 2: Preparar la Computadora del Cliente
Paso 4: Colocar cloudflared.exe
Crear el directorio: C:\Cloudflared\bin\ (o usar C:\Program Files\Cloudflare\ si ya está instalado allí).

Colocar el cloudflared.exe en esa ruta.

Verificar en CMD: "C:\Cloudflared\bin\cloudflared.exe" --version

Paso 5: Configurar el Token en el Sistema
Para que la aplicación frmPrincipal inicie el túnel automáticamente, el token debe estar guardado en el equipo local.

Crear el archivo: C:\Jaeger Soft\cf.txt

Pegar únicamente el token (sin comillas, sin espacios extra). Ejemplo:

text
eyJhIjoiY2...resto_del_token
Guardar y cerrar el archivo.

Fase 3: Configuración en el Código (frmPrincipal.cs)
El sistema arranca el túnel como un proceso hijo, igual que el servidor web.

Paso 6: Método de Arranque
Asegurarse de que el método ArrancarTunelCloudflare() esté implementado y se llame en el constructor de frmPrincipal:

csharp
private bool ArrancarTunelCloudflare()
{
    try
    {
        string rutaToken = @"C:\Jaeger Soft\cf.txt";
        if (!File.Exists(rutaToken)) return false;

        string token = File.ReadAllText(rutaToken).Trim();
        if (string.IsNullOrEmpty(token)) return false;

        string rutaCloudflared = @"C:\Cloudflared\bin\cloudflared.exe"; // Ajustar según instalación
        if (!File.Exists(rutaCloudflared)) return false;

        ProcessStartInfo info = new ProcessStartInfo();
        info.FileName = rutaCloudflared;
        info.Arguments = $"tunnel run --token {token}";
        info.WindowStyle = ProcessWindowStyle.Hidden;
        info.CreateNoWindow = true;
        info.UseShellExecute = false;
        info.WorkingDirectory = Path.GetDirectoryName(rutaCloudflared);

        _procesoTunel = Process.Start(info);
        return _procesoTunel != null;
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error iniciando túnel Cloudflare: " + ex.Message);
        return false;
    }
}
Paso 7: Cierre Limpio
Al cerrar la aplicación, asegurarse de matar el proceso:

csharp
public void DetenerTunel()
{
    try
    {
        if (_procesoTunel != null && !_procesoTunel.HasExited)
        {
            _procesoTunel.Kill();
            _procesoTunel.WaitForExit(1000);
        }
    }
    catch { }
}
Fase 4: Verificación
Paso 8: Verificación Local
Abrir en el navegador http://localhost:7075 (o /health) y verificar que funciona.

Paso 9: Verificación Pública
Abrir la aplicación frmPrincipal (esto iniciará el túnel).

En el panel de Cloudflare, verificar que el túnel pase a estado Healthy.

Desde cualquier red externa (ej. datos móviles), abrir:

text
https://{subdominio}.jaeger-soft.com/health
Debe devolver la respuesta correcta.

Consideraciones Clave
Un túnel por cliente: Nunca reutilices un túnel de pruebas para un cliente real. Cada cliente debe tener su propio túnel y su propio token en cf.txt.

El Token es la llave: Si el token se filtra, cualquiera puede ejecutar ese túnel. No lo subas a Git.

No usar Quick Tunnel: Nunca uses cloudflared tunnel --url en producción.

Sin puertos abiertos: El túnel solo requiere conexión saliente (puerto 7844). No abrir puertos en el router.

Seguridad de la App: Cloudflare solo da conectividad. Blazor debe tener su propio Login.