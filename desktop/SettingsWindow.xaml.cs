using System.Windows;
using System.Windows.Controls;

namespace DshPetMate.Desktop;

public partial class SettingsWindow : Window
{
    private readonly MainWindow ownerWindow;
    private bool ready;

    public SettingsWindow(MainWindow ownerWindow)
    {
        InitializeComponent();
        this.ownerWindow = ownerWindow;
        Owner = ownerWindow;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SizeSlider.Value = ownerWindow.CharacterSize;
        OpacitySlider.Value = ownerWindow.BackgroundOpacity * 100;
        SelectColor(ownerWindow.BackgroundColorHex);
        ShowTitleCheck.IsChecked = ownerWindow.ShowTitle;
        ShowStatusCheck.IsChecked = ownerWindow.ShowStatus;
        UpdateLabels();
        ready = true;
    }

    private void SelectColor(string hex)
    {
        foreach (var item in ColorBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag as string, hex, StringComparison.OrdinalIgnoreCase))
            {
                ColorBox.SelectedItem = item;
                return;
            }
        }
        ColorBox.SelectedIndex = 0;
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        UpdateLabels();
        ownerWindow.SetCharacterSize(SizeSlider.Value);
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        UpdateLabels();
        ApplyBackground();
    }

    private void ColorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        ApplyBackground();
    }

    private void ChromeCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        ownerWindow.SetChromeVisibility(
            ShowTitleCheck.IsChecked == true,
            ShowStatusCheck.IsChecked == true);
    }

    private void ApplyBackground()
    {
        if (ColorBox.SelectedItem is ComboBoxItem { Tag: string hex })
        {
            ownerWindow.SetBackground(OpacitySlider.Value / 100, hex);
        }
    }

    private void UpdateLabels()
    {
        SizeValueText.Text = $"{(int)Math.Round(SizeSlider.Value)} px";
        OpacityValueText.Text = $"{(int)Math.Round(OpacitySlider.Value)}%";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
