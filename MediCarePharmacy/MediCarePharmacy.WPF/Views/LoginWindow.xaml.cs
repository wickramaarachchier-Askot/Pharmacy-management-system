using System.Windows;
using MediCarePharmacy.WPF.ViewModels;

namespace MediCarePharmacy.WPF.Views;

public partial class LoginWindow : Window
{
    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) =>
        {
            UsernameBox.Focus();
            await viewModel.CheckDatabaseAsync();
        };
    }
}
