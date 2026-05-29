using HBYWCZP238.Attritubes;
using HBYWCZP238.ViewModel.CZPallet;
using System.Windows;
using System.Windows.Controls;


namespace HBYWCZP238.View.CZPallet;
[PowerView(PowerEnum.报警日志)]
public partial class WarningLogView : Page
{
    public WarningLogViewModel ViewModel { get; }
    public WarningLogView()
    {
        ViewModel = App.GetService<WarningLogViewModel>();
        DataContext = this;
        InitializeComponent();
    }

    private void WarningLogView_OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.RefreshContext();
    }
}