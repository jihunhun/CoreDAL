using Microsoft.AspNetCore.Builder;
using CoreDAL.SettingsUI.Configuration;
using CoreDAL.SettingsUI.Middleware;

namespace CoreDAL;

/// <summary>
/// CoreDAL Settings UI 미들웨어 등록 확장 메서드
/// </summary>
public static class ApplicationBuilderExtensions
{
    /// <summary>
    /// CoreDAL Settings UI 미들웨어를 등록합니다.
    /// 지정된 경로에서만 동작하여 다른 API 성능에 영향을 주지 않습니다.
    /// </summary>
    /// <param name="app">IApplicationBuilder</param>
    /// <param name="configure">옵션 설정 액션 (선택)</param>
    /// <returns>IApplicationBuilder (체이닝용)</returns>
    /// <example>
    /// // 기본 설정
    /// app.UseCoreDALSettingsUI();
    ///
    /// // 커스텀 경로 + 보안 설정
    /// app.UseCoreDALSettingsUI(options =>
    /// {
    ///     options.RoutePrefix = "private/db-settings";
    ///     options.LocalHostOnly = true;
    ///     options.ReadOnlyMode = false;
    ///     options.EnableConnectionStringEncryption = true;
    /// });
    /// </example>
    public static IApplicationBuilder UseCoreDALSettingsUI(
        this IApplicationBuilder app,
        Action<CoreDALSettingsUIOptions>? configure = null)
    {
        if (app == null) throw new ArgumentNullException(nameof(app));

        var options = new CoreDALSettingsUIOptions();
        configure?.Invoke(options);

        var prefix = "/" + options.RoutePrefix.Trim('/');

        app.Map(prefix, settingsApp =>
        {
            settingsApp.UseMiddleware<CoreDALSettingsUIMiddleware>(options);
        });

        return app;
    }
}
