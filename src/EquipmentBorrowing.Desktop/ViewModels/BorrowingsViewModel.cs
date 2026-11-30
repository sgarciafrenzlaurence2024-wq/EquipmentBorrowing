using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Models;
using EquipmentBorrowing.Desktop.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class BorrowingsViewModel : ApiViewModel
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<BorrowingItem> _borrowings = new();
    [ObservableProperty] private BorrowingItem? _selectedBorrowing;
    [ObservableProperty] private ObservableCollection<StudentItem> _students = new();
    [ObservableProperty] private StudentItem? _historyStudent;
    [ObservableProperty] private ObservableCollection<EquipmentItem> _equipments = new();
    [ObservableProperty] private EquipmentItem? _historyEquipment;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private int _statusFilterIndex;
    [ObservableProperty] private int _sortFieldIndex;
    [ObservableProperty] private int _sortDirectionIndex = 1;

    public BorrowingsViewModel(ApiClient api)
    {
        _api = api;
    }

    // Reloads students, equipment and the active borrowings from the API.
    protected override async Task LoadCoreAsync()
    {
        var students = await _api.GetStudentsAsync();
        var equipment = await _api.GetEquipmentAsync();
        var borrowings = await _api.GetBorrowingsAsync(status: "Active");

        Students = new ObservableCollection<StudentItem>(students.Select(StudentItem.From));
        Equipments = new ObservableCollection<EquipmentItem>(equipment.Select(EquipmentItem.From));
        Borrowings = new ObservableCollection<BorrowingItem>(borrowings.Select(BorrowingItem.From));

        if (Borrowings.Count == 0) StatusMessage = "No active borrowings found.";
    }

    [RelayCommand]
    private async Task ReturnSelectedAsync()
    {
        var selected = SelectedBorrowing;
        if (selected is null)
        {
            StatusMessage = "Please select a borrowing record to return.";
            return;
        }

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.ReturnAsync(selected.Id);   // the server sets the return date
            StatusMessage = "Equipment returned successfully.";
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task SearchBorrowingsAsync()
    {
        var status = StatusFilterIndex switch { 1 => "Active", 2 => "Returned", _ => "All" };
        var sort = SortFieldIndex == 1 ? "expectedReturnDate" : "borrowedDate";
        var direction = SortDirectionIndex == 0 ? "asc" : "desc";

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            var rows = await _api.GetBorrowingsAsync(SearchText, status, sort, direction);
            Borrowings = new ObservableCollection<BorrowingItem>(rows.Select(BorrowingItem.From));
            if (Borrowings.Count == 0) StatusMessage = "No matching borrowing records found.";
        });
    }

    [RelayCommand]
    private async Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        StatusFilterIndex = 0;
        SortFieldIndex = 0;
        SortDirectionIndex = 1;
        StatusMessage = string.Empty;
        await LoadDataAsync();
    }

    [RelayCommand]
    private async Task LoadStudentHistoryAsync()
    {
        var student = HistoryStudent;
        if (student is null)
        {
            StatusMessage = "Please select a student to view borrowing history.";
            return;
        }

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            var rows = await _api.GetStudentBorrowingsAsync(student.Id);
            Borrowings = new ObservableCollection<BorrowingItem>(rows.Select(BorrowingItem.From));
            StatusMessage = Borrowings.Count == 0
                ? $"No borrowing history for {student.Name}."
                : $"Showing {Borrowings.Count} record(s) for {student.Name}.";
        });
    }

    [RelayCommand]
    private async Task LoadEquipmentHistoryAsync()
    {
        var item = HistoryEquipment;
        if (item is null)
        {
            StatusMessage = "Please select an equipment item to view borrowing history.";
            return;
        }

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            var rows = await _api.GetEquipmentBorrowingsAsync(item.Id);
            Borrowings = new ObservableCollection<BorrowingItem>(rows.Select(BorrowingItem.From));
            StatusMessage = Borrowings.Count == 0
                ? $"No borrowing history for {item.Name}."
                : $"Showing {Borrowings.Count} record(s) for {item.Name}.";
        });
    }

    // Kept so the existing button and binding still work. The desktop has no database access,
    // so resetting data is done on the API's database with docs/seed-lab5.sql.
    [RelayCommand]
    private Task ResetDatabaseAsync()
    {
        StatusMessage = "Resetting data is no longer done from the desktop. Run docs/seed-lab5.sql on the API's database, then press refresh.";
        return Task.CompletedTask;
    }
}