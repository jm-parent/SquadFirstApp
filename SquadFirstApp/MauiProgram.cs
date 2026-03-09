using Microsoft.Extensions.Logging;
using SquadFirstApp.Services;
using SquadFirstApp.Views;

namespace SquadFirstApp
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            builder.Services.AddTransient<WelcomePage>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<IGitHubCopilotService, GitHubCopilotService>();
            builder.Services.AddTransient<AIAssistantPage>();

#if DEBUG
    		builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
