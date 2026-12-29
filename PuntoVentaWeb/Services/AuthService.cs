using Microsoft.Data.SqlClient;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace PuntoVentaWeb.Services
{
    public class UsuarioAutenticado
    {
        public string IdUsuario { get; set; } = string.Empty;
        public string NombreUsuario { get; set; } = string.Empty;
        public List<string> Permisos { get; set; } = new();
    }

    public class AuthService
    {
        private readonly string _connectionString;

        public AuthService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("SQL")
                ?? throw new InvalidOperationException("No se encontró ConnectionStrings:SQL.");
        }

        public static string HashPassword(string plainText)
        {
            byte[] inputBytes = Encoding.UTF8.GetBytes(plainText ?? string.Empty);
            byte[] hashBytes = SHA256.HashData(inputBytes);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            byte[] ba = Encoding.UTF8.GetBytes(a);
            byte[] bb = Encoding.UTF8.GetBytes(b);
            return CryptographicOperations.FixedTimeEquals(ba, bb);
        }

        public async Task<UsuarioAutenticado?> ValidarCredencialesAsync(string usuario, string password)
        {
            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrEmpty(password))
                return null;

            string? idUsuario = null;
            string? storedHash = null;

            await using (var con = new SqlConnection(_connectionString))
            {
                await con.OpenAsync();
                const string sql = "SELECT Id, Contraseña FROM Usuarios WHERE Usuario = @usuario;";
                await using (var cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@usuario", usuario.Trim());
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        idUsuario = reader["Id"].ToString();
                        storedHash = reader["Contraseña"] != DBNull.Value ? reader["Contraseña"].ToString() : string.Empty;
                    }
                }
            }

            if (string.IsNullOrEmpty(idUsuario) || string.IsNullOrEmpty(storedHash))
                return null;

            string computed = HashPassword(password);
            if (!FixedTimeEquals(computed, storedHash.Trim().ToLowerInvariant()))
                return null;

            var permisos = await ObtenerPermisosAsync(idUsuario);
            return new UsuarioAutenticado
            {
                IdUsuario = idUsuario,
                NombreUsuario = usuario.Trim(),
                Permisos = permisos
            };
        }

        public async Task<UsuarioAutenticado?> ConsumirTokenSsoAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;

            string? idUsuario = null;
            string? nombreUsuario = null;

            await using (var con = new SqlConnection(_connectionString))
            {
                await con.OpenAsync();
                // Operación atómica: marca Usado = 1 solo si no ha expirado y aún no se ha usado.
                const string sql = @"
                    UPDATE dbo.TokensSesionWeb
                    SET Usado = 1
                    OUTPUT INSERTED.IdUsuario, INSERTED.NombreUsuario
                    WHERE Token = @token
                      AND Usado = 0
                      AND ExpiraEn > GETDATE();";

                await using (var cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@token", token.Trim());
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        idUsuario = reader["IdUsuario"].ToString();
                        nombreUsuario = reader["NombreUsuario"].ToString();
                    }
                }
            }

            if (string.IsNullOrEmpty(idUsuario) || string.IsNullOrEmpty(nombreUsuario))
                return null;

            var permisos = await ObtenerPermisosAsync(idUsuario);
            return new UsuarioAutenticado
            {
                IdUsuario = idUsuario,
                NombreUsuario = nombreUsuario,
                Permisos = permisos
            };
        }

        public async Task<List<string>> ObtenerPermisosAsync(string idUsuario)
        {
            var permisos = new List<string>();
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();
            const string sql = "SELECT Permiso FROM PermisosUsuario WHERE IdUsuario = @idUsuario;";
            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@idUsuario", idUsuario);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                if (reader["Permiso"] != DBNull.Value)
                    permisos.Add(reader["Permiso"].ToString()!.ToUpperInvariant());
            }
            return permisos;
        }

        public async Task<List<string>> ListarUsuariosAsync()
        {
            var usuarios = new List<string>();
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();
            const string sql = "SELECT Usuario FROM Usuarios ORDER BY Usuario;";
            await using var cmd = new SqlCommand(sql, con);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                if (reader["Usuario"] != DBNull.Value)
                    usuarios.Add(reader["Usuario"].ToString()!);
            }
            return usuarios;
        }

        public static ClaimsPrincipal CrearPrincipal(UsuarioAutenticado user, string scheme)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.IdUsuario),
                new Claim(ClaimTypes.Name, user.NombreUsuario)
            };

            foreach (var p in user.Permisos)
            {
                claims.Add(new Claim(ClaimTypes.Role, p));
            }

            var identity = new ClaimsIdentity(claims, scheme);
            return new ClaimsPrincipal(identity);
        }
    }
}
