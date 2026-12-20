using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.ViewModels;

public class UserManagementViewModel
{
    public List<UserListItemViewModel> Users { get; set; } = new();
}

public class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? StudentNumber { get; set; }

    public string Role { get; set; } = string.Empty;

    public int NoShowCount { get; set; }

    public bool IsLocked { get; set; }
}

public class UserRoleViewModel
{
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Required]
    public string SelectedRole { get; set; } = string.Empty;

    public List<string> Roles { get; set; } = new();
}