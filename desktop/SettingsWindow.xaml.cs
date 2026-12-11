using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DshPetMate.Desktop;

public partial class SettingsWindow : Window
{
    private readonly MainWindow ownerWindow;
    private readonly System.Windows.Threading.DispatcherTimer nameTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(400),
    };
    private string pendingPetName = string.Empty;
    private bool ready;

    public SettingsWindow(MainWindow ownerWindow)
    {
        InitializeComponent();
        this.ownerWindow = ownerWindow;
        Owner = ownerWindow;
        nameTimer.Tick += (_, _) => FlushPetName();
        Loaded += OnLoaded;
        Closed += (_, _) => FlushPetName();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        pendingPetName = ownerWindow.PetName;
        PetNameBox.Text = ownerWindow.PetName;
        SizeSlider.Value = ownerWindow.CharacterSize;
        OpacitySlider.Value = ownerWindow.BackgroundOpacity * 100;
        SelectColor(ownerWindow.BackgroundColorHex);
        ShowTitleCheck.IsChecked = ownerWindow.ShowTitle;
        ShowStatusCheck.IsChecked = ownerWindow.ShowStatus;
        NotificationSoundCheck.IsChecked = ownerWindow.NotificationSound;
        AutoShowOnApprovalCheck.IsChecked = ownerWindow.AutoShowOnApproval;
        UpdateCharacterPath();
        UpdateLabels();
        ready = true;
    }

    private void PetNameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        // Typing must not rewrite settings.json on every keystroke.
        pendingPetName = PetNameBox.Text;
        nameTimer.Stop();
        nameTimer.Start();
    }

    private void FlushPetName()
    {
        nameTimer.Stop();
        if (!ready) return;
        ownerWindow.SetPetName(pendingPetName);
    }

    private void NotificationCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        ownerWindow.SetNotificationSound(NotificationSoundCheck.IsChecked == true);
        ownerWindow.SetAutoShowOnApproval(AutoShowOnApprovalCheck.IsChecked == true);
    }

    private void UpdateCharacterPath()
    {
        CharacterPathText.Text = ownerWindow.CharacterDirectory;
    }

    private void ChangeCharacter_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "选择角色文件夹",
            Multiselect = false,
        };
        var current = ownerWindow.CharacterDirectory;
        if (Directory.Exists(current)) dialog.InitialDirectory = current;
        if (dialog.ShowDialog(this) != true) return;
        ownerWindow.SetCharacterDirectory(dialog.FolderName);
        UpdateCharacterPath();
    }

    private void ResetCharacter_Click(object sender, RoutedEventArgs e)
    {
        ownerWindow.ResetCharacterDirectory();
        UpdateCharacterPath();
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

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
