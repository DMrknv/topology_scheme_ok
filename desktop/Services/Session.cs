using System;
using System.Text.RegularExpressions;
using RemBuro.Domain;

namespace RemBuro.Services
{
    // Only in process memory; never trust a role selected or saved on this computer.
    public sealed class Session
    {
        public string Token { get; set; }
        public string Role { get; set; }
        public string Name { get; set; }
        public bool IsManager { get { return Role == "manager"; } }
        public string RoleName { get { return IsManager ? "Менеджер" : "Дежурный"; } }
        internal void Validate()
        {
            if ((Role != "manager" && Role != "duty") || !Regex.IsMatch(Token ?? "", @"\A[A-F0-9]{64}\z"))
                throw new DeskError("Служба не подтвердила роль и сеанс.");
        }
        internal static Uri Endpoint(string value)
        {
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw new DeskError("Администратор должен задать REMBURO_API_URL: полный HTTPS-адрес службы index.php, без паролей и параметров.");
            return uri;
        }
    }
}
