using System;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Security.Cryptography;

namespace JaegerSoft
{
    public static class WebSsoHelper
    {
        private const string BaseUrl = "http://localhost:5000";

        /// <summary>
        /// Genera un token SSO de un solo uso (válido por 60 segundos), lo guarda en TokensSesionWeb
        /// y abre el navegador predeterminado en la ruta indicada de PuntoVentaWeb.
        /// </summary>
        public static void AbrirConSso(string returnUrl = "/")
        {
            if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/"))
                returnUrl = "/";

            string idUsuario = Sesion.IdUsuario ?? string.Empty;
            string nombreUsuario = Sesion.NombreUsuario ?? string.Empty;

            if (string.IsNullOrWhiteSpace(idUsuario) || string.IsNullOrWhiteSpace(nombreUsuario))
            {
                // Sin sesión de WinForms: abrir directamente (la web pedirá login).
                Process.Start(new ProcessStartInfo
                {
                    FileName = BaseUrl + returnUrl,
                    UseShellExecute = true
                });
                return;
            }

            string token = GenerarTokenSeguro();

            using (var con = new SqlConnection(Conexion.CadSQL))
            {
                con.Open();
                const string sql = @"
                    INSERT INTO dbo.TokensSesionWeb (Token, IdUsuario, NombreUsuario, ExpiraEn, Usado)
                    VALUES (@token, @idUsuario, @nombreUsuario, DATEADD(SECOND, 60, GETDATE()), 0);";
                using (var cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@token", token);
                    cmd.Parameters.AddWithValue("@idUsuario", idUsuario);
                    cmd.Parameters.AddWithValue("@nombreUsuario", nombreUsuario);
                    cmd.ExecuteNonQuery();
                }
            }

            string urlFinal = $"{BaseUrl}/sso?token={Uri.EscapeDataString(token)}&returnUrl={Uri.EscapeDataString(returnUrl)}";
            Process.Start(new ProcessStartInfo
            {
                FileName = urlFinal,
                UseShellExecute = true
            });
        }

        private static string GenerarTokenSeguro()
        {
            byte[] bytes = new byte[32];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }
    }
}
