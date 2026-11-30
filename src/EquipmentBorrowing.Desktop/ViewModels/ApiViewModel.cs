using CommunityToolkit.Mvvm.ComponentModel;
using EquipmentBorrowing.Desktop.Services;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace EquipmentBorrowing.Desktop.ViewModels;

public abstract partial class ApiViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    // Reload everything this screen shows, straight from the API. Does not touch IsBusy.
    protected abstract Task LoadCoreAsync();

    public Task LoadDataAsync() => RunAsync(LoadCoreAsync);

    // Runs an API action without blocking the UI and turns every failure into a readable message.
    protected async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        catch (ApiException e)
        {
            var message = e.UserMessage;
            // A missing record means our lists are stale. An unknown outcome means staff must
            // see fresh data before deciding. Reload, but never retry the write automatically.
            if (e.Kind is ApiFailureKind.NotFound or ApiFailureKind.UnknownOutcome)
            {
                try { await LoadCoreAsync(); } catch (ApiException) { }
            }
            StatusMessage = message;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
            StatusMessage = "Something went wrong in the application. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}