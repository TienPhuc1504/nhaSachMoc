namespace MVC_nhaSach.Services;

public static class UploadStorage
{
    public const string RequestPath = "/uploads";

    public static string RootPath
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("UPLOAD_STORAGE_PATH");
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured.Trim();
            }

            // Azure App Service (Linux/Windows): persist uploads under $HOME/data so
            // they survive container restarts and never collide with read-only wwwroot.
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")))
            {
                var azureHome = Environment.GetEnvironmentVariable("HOME");
                if (!string.IsNullOrWhiteSpace(azureHome))
                {
                    return Path.Combine(azureHome, "data", "MVC_nhaSach", "uploads");
                }
            }

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var baseDir = !string.IsNullOrWhiteSpace(localAppData)
                ? localAppData
                : Path.GetTempPath();

            return Path.Combine(baseDir, "MVC_nhaSach", "uploads");
        }
    }
}
