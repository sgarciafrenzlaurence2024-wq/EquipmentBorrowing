using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using EquipmentBorrowing.Desktop.Services;
using EquipmentBorrowing.Desktop.ViewModels;
using EquipmentBorrowing.Desktop.Views;

namespace EquipmentBorrowing.Desktop;

public partial class App : Avalonia.Application
{
    public static IServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var baseUrl = Environment.GetEnvironmentVariable("EQUIPMENT_API_URL") ?? "http://localhost:5080/";
        if (!baseUrl.EndsWith('/')) baseUrl += "/";

        var collection = new ServiceCollection();

        // The timeout stops a dead server from leaving the loading indicator on forever.
        collection.AddSingleton(new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(15) });
        collection.AddSingleton<ApiClient>();

        collection.AddTransient<EquipmentViewModel>();
        collection.AddTransient<BorrowingsViewModel>();
        collection.AddTransient<MainWindowViewModel>();

        Services = collection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainWindowViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}