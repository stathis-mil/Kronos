using System.Windows.Controls;
using Kronos.ViewModels;

namespace Kronos.Views.Pages
{
    public partial class DocumentsPage : Page
    {
        public DocumentsPage()
        {
            InitializeComponent();
            DataContext = App.GetService<DocumentViewModel>();
        }
    }
}

