using System.Windows;
using MediCarePharmacy.WPF.ViewModels;

namespace MediCarePharmacy.WPF.Views;

public partial class ChangePasswordWindow : Window
{
    public ChangePasswordWindow(ChangePasswordViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.RequestClose += (_, _) => Close();
    }
}
