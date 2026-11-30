using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Desktop.Models;
using EquipmentBorrowing.Desktop.Services;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentViewModel : ApiViewModel
{
    private readonly ApiClient _api;

    [ObservableProperty]
    private ObservableCollection<EquipmentItem> _equipments = new();

    [ObservableProperty]
    private ObservableCollection<StudentItem> _students = new();

    [ObservableProperty]
    private EquipmentItem? _selectedEquipment;

    [ObservableProperty]
    private StudentItem? _selectedStudent;

    [ObservableProperty]
    private DateTimeOffset? _expectedReturnDate = DateTimeOffset.Now.AddDays(7);

    [ObservableProperty]
    private bool _showAvailableOnly;

    // Student management fields (UC-12, UC-13, UC-14)
    [ObservableProperty] private string _studentNumberInput = string.Empty;
    [ObservableProperty] private string _studentNameInput = string.Empty;
    [ObservableProperty] private string _studentContactInput = string.Empty;

    // Equipment management fields (UC-15, UC-16)
    [ObservableProperty] private string _equipmentCodeInput = string.Empty;
    [ObservableProperty] private string _equipmentNameInput = string.Empty;
    [ObservableProperty] private string _equipmentDescriptionInput = string.Empty;

    public EquipmentViewModel(ApiClient api)
    {
        _api = api;
    }

    partial void OnSelectedStudentChanged(StudentItem? value)
    {
        if (value is not null)
        {
            StudentNumberInput = value.StudentNumber;
            StudentNameInput = value.Name;
            StudentContactInput = value.ContactInfo ?? string.Empty;
        }
    }

    partial void OnSelectedEquipmentChanged(EquipmentItem? value)
    {
        if (value is not null)
        {
            EquipmentCodeInput = value.Code;
            EquipmentNameInput = value.Name;
            EquipmentDescriptionInput = value.Description ?? string.Empty;
        }
    }

    // Always reloads from the API, so availability is never guessed locally.
    protected override async Task LoadCoreAsync()
    {
        var equipment = await _api.GetEquipmentAsync(ShowAvailableOnly ? true : null);
        var students = await _api.GetStudentsAsync();

        Equipments = new ObservableCollection<EquipmentItem>(equipment.Select(EquipmentItem.From));
        Students = new ObservableCollection<StudentItem>(students.Select(StudentItem.From));

        if (Equipments.Count == 0)
            StatusMessage = ShowAvailableOnly ? "No available equipment found." : "Equipment catalog is empty.";
    }

    [RelayCommand]
    private async Task ToggleAvailableFilterAsync()
    {
        ShowAvailableOnly = !ShowAvailableOnly;
        await LoadDataAsync();
    }

    [RelayCommand]
    private async Task BorrowAsync()
    {
        var student = SelectedStudent;
        var item = SelectedEquipment;
        if (item is null || student is null || ExpectedReturnDate is null)
        {
            StatusMessage = "Please select a student, equipment item, and expected return date.";
            return;
        }

        var due = DateOnly.FromDateTime(ExpectedReturnDate.Value.DateTime);
        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.CreateBorrowingAsync(new CreateBorrowingRequest(student.Id, item.Id, due));
            StatusMessage = "Equipment borrowed successfully.";
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task CheckoutMultipleAsync(IList? selectedItems)
    {
        var student = SelectedStudent;
        if (student is null || ExpectedReturnDate is null)
        {
            StatusMessage = "Please select a student and expected return date for multi-item checkout.";
            return;
        }

        var ids = selectedItems?.OfType<EquipmentItem>().Select(e => e.Id).ToList() ?? new List<int>();
        if (ids.Count == 0)
        {
            StatusMessage = "Please select at least one equipment item.";
            return;
        }

        var due = DateOnly.FromDateTime(ExpectedReturnDate.Value.DateTime);
        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            // One item uses the single endpoint. Two or more use the atomic multi-item endpoint.
            if (ids.Count == 1)
                await _api.CreateBorrowingAsync(new CreateBorrowingRequest(student.Id, ids[0], due));
            else
                await _api.CheckoutAsync(new CheckoutRequest(student.Id, ids, due));

            StatusMessage = $"Checkout completed for {ids.Count} item(s).";
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task RegisterStudentAsync()
    {
        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.CreateStudentAsync(new StudentWriteRequest(StudentNumberInput, StudentNameInput, StudentContactInput));
            StatusMessage = "Student registered successfully.";
            StudentNumberInput = string.Empty;
            StudentNameInput = string.Empty;
            StudentContactInput = string.Empty;
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task UpdateStudentAsync()
    {
        var student = SelectedStudent;
        if (student is null)
        {
            StatusMessage = "Please select a student to update.";
            return;
        }

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.UpdateStudentAsync(student.Id, new StudentWriteRequest(StudentNumberInput, StudentNameInput, StudentContactInput));
            StatusMessage = "Student updated successfully.";
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task SetEligibilityAsync(string mode)
    {
        var student = SelectedStudent;
        if (student is null)
        {
            StatusMessage = "Please select a student first.";
            return;
        }

        var allow = string.Equals(mode, "Permit", StringComparison.OrdinalIgnoreCase);
        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.SetEligibilityAsync(student.Id, allow);
            StatusMessage = allow ? "Student is now permitted to borrow." : "Student is now restricted from borrowing.";
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task RegisterEquipmentAsync()
    {
        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.CreateEquipmentAsync(new EquipmentWriteRequest(EquipmentCodeInput, EquipmentNameInput, EquipmentDescriptionInput));
            StatusMessage = "Equipment registered successfully.";
            EquipmentCodeInput = string.Empty;
            EquipmentNameInput = string.Empty;
            EquipmentDescriptionInput = string.Empty;
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task UpdateEquipmentAsync()
    {
        var item = SelectedEquipment;
        if (item is null)
        {
            StatusMessage = "Please select an equipment item to update.";
            return;
        }

        StatusMessage = string.Empty;
        await RunAsync(async () =>
        {
            await _api.UpdateEquipmentAsync(item.Id, new EquipmentWriteRequest(EquipmentCodeInput, EquipmentNameInput, EquipmentDescriptionInput));
            StatusMessage = "Equipment updated successfully.";
            await LoadCoreAsync();
        });
    }
}