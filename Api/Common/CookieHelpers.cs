using Microsoft.AspNetCore.Http;

namespace Api.Common;

public static class CookieHelpers
{
    public const string AuthCookieName = "auth_token";

    public static void SetAuthCookie(this HttpContext context, string token, DateTime expiresAt)
    {
        var options = BuildOptions(context);
        options.Expires = expiresAt;

        context.Response.Cookies.Append(AuthCookieName, token, options);
    }

    public static void ClearAuthCookie(this HttpContext context)
    {
        // Borrar una cookie es expirarla en el pasado. Se reusan las mismas opciones
        // del set (Path y Secure) para que el browser matchee la cookie exacta y no
        // deje viva una copia valida.
        context.Response.Cookies.Delete(AuthCookieName, BuildOptions(context));
    }

    private static CookieOptions BuildOptions(HttpContext context)
    {
        // Secure tiene que reflejar el esquema que usa el browser, no el del socket ni
        // el nombre del environment. Request.IsHttps es la fuente de verdad: con
        // UseForwardedHeaders la app lo conoce incluso detras de un proxy que termina
        // TLS, donde la conexion con el contenedor es http plano.
        //
        // No se fuerza por environment a proposito: docker-compose corre la app en
        // Production sobre http://localhost:8080, y ahi una cookie con Secure seria
        // rechazada por el browser, rompiendo el login local.
        return new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = context.Request.IsHttps,
            Path = "/"
        };
    }
}
