namespace Servus.Mobile.Features.Schedule;

public partial class MyRostersPage : ContentPage
{
    private readonly MyRostersViewModel _viewModel;

    public MyRostersPage(MyRostersViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.LoadCommand.Execute(null);
    }
}
