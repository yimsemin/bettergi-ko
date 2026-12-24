using System.Windows.Controls;
using BetterGenshinImpact.ViewModel.Pages;

namespace BetterGenshinImpact.View.Pages;

/// <summary>한국어판: 사용 안내</summary>
public partial class KoreanGuidePage : UserControl
{
    public KoreanGuidePage(KoreanGuideViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
