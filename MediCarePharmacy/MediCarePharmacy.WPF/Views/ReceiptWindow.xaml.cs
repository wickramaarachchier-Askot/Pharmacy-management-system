using System.Windows;
using MediCarePharmacy.WPF.ViewModels;

namespace MediCarePharmacy.WPF.Views;

public partial class ReceiptWindow : Window
{
    public ReceiptWindow(ReceiptViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();
}
