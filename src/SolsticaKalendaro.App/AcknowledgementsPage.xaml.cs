using SolsticaKalendaro.App.Resources.Strings;

namespace SolsticaKalendaro.App;

/// <summary>
/// Who helped: the Esperanto's reviewer and the family who tested the app. Words only, with no
/// link and nothing to tap but the way back.
///
/// The names of the testers are a string of their own in each language rather than part of the
/// sentence, because two of them carry the language's article and plural. They are first names
/// only, and only those of people who agreed to appear.
/// </summary>
public partial class AcknowledgementsPage : ContentPage
{
    public AcknowledgementsPage()
    {
        InitializeComponent();

        SemanticProperties.SetHint(BackButton, AppStrings.HintBack);

        TitleLabel.Text = AppStrings.MenuAcknowledgements;

        EsperantoHeading.Text = AppStrings.SectionEsperanto.ToUpper(Language.Culture);
        EsperantoLabel.Text = AppStrings.AcknowledgementsEsperanto;

        TestingHeading.Text = AppStrings.SectionTesting.ToUpper(Language.Culture);
        TestingLabel.Text = string.Format(Language.Culture, AppStrings.AcknowledgementsTesting,
                                          AppStrings.AcknowledgementsTesters);
    }

    private void OnBackClicked(object? sender, EventArgs e) => Navigation.PopAsync();
}
