using System.Windows.Controls;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class ObligationsPage : Page
    {
        public ObligationsPage()
        {
            InitializeComponent();
            DataContext = App.GetService<ObligationViewModel>();
        }
    }
}

