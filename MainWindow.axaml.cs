using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Threading.Tasks;
namespace PomodoroTimer;
using System.Threading;
using Avalonia.Controls.Shapes;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

public class TimerState
{
    public bool IsPaused { get; set; } = false;
    public bool IsEnabled { get; set; } = false;
    public string[] InitialTime { get; set; } = new string[2];
    public CancellationTokenSource? Cts { get; set; }
}


public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private readonly TimerState timerState = new();


    private (TimerState state, Button btn, TextBox txtm, TextBox txts) GetTimerData(string? name)
    {
        switch (name)
        {
            case "Pomodoro" or "PomodoroButton" or "StopPomodoroButton":
                return (timerState, PomodoroButton, PomodoroTextBoxM, PomodoroTextBoxS);
            case "Break" or "BreakButton" or "StopBreakButton":
                return (timerState, BreakButton, BreakTextBoxM, BreakTextBoxS);
        }
        throw new ArgumentException("Unrecognized button");
    }


    private async Task NotificationSound()
    {
        Core.Initialize();
        string filePath = "Assets/Sounds/bells-notification.wav";

        using var libvlc = new LibVLC();
        using var mediaPlayer = new MediaPlayer(libvlc);

        using var media = new Media(libvlc, filePath, FromType.FromPath);

        mediaPlayer.Play(media);
        await Task.Delay(2300);
    }


    private async Task PreStartTimer(Button button, TextBox textBoxM, TextBox textBoxS, TimerState timerState)
    {
        if (button != null && textBoxM != null && textBoxS != null && timerState != null && textBoxM.Text != null && textBoxS.Text != null && textBoxM.Text.Length == 2 && textBoxS.Text.Length == 2)
        {
            string[] initialTime = [textBoxM.Text, textBoxS.Text];
            int mins= Convert.ToInt32(initialTime[0]);
            int secs = Convert.ToInt32(initialTime[1]);

            if (mins < 61 && secs < 61)
            {
                int secondsLeft = 0;
                secondsLeft += mins * 60;
                secondsLeft += secs;

                if (secondsLeft > 0)
                {
                    timerState.Cts = new CancellationTokenSource();
                    var token = timerState.Cts.Token;

                    button.Content = "Pause";
                    textBoxM.IsReadOnly = true;
                    textBoxS.IsReadOnly = true;
                    timerState.IsEnabled = true;
                    timerState.IsPaused = false;

                    timerState.InitialTime = initialTime;
                    await StartTimer(secondsLeft, button, textBoxM, textBoxS, initialTime, timerState, token);
                }
            }
        }
    }


    private async Task StartTimer(int secondsLeft, Button button, TextBox textBoxM, TextBox textBoxS, string[] initialTime, TimerState timerState, CancellationToken token)
    {
        try
        {
            while (secondsLeft > 0 && timerState.IsEnabled)
            {
                token.ThrowIfCancellationRequested();
                if (!timerState.IsPaused)
                {
                    TimeSpan ts = TimeSpan.FromSeconds(secondsLeft);
                    textBoxM.Text = $"{ts.Minutes:D2}";
                    textBoxS.Text = $"{ts.Seconds:D2}";
                    secondsLeft--;
                    await Task.Delay(1000, token);
                }
                else
                {
                    await Task.Delay(100, token);
                }
            }
        }
        catch (OperationCanceledException) {}

        if (secondsLeft == 0)
        {
            timerState.IsEnabled = false;
            textBoxM.Text = "00";
            textBoxS.Text = "00";

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                switch (textBoxM.Name)
                {
                    case "PomodoroTextBoxM":
                        Process.Start("notify-send", "\"Pomodoro Timer ⏰\" \"It's time for a break ☕\"");
                        break;
                    case "BreakTextBoxM":
                        Process.Start("notify-send", "\"Pomodoro Timer ⏰\" \"It's time to focus 📚\"");
                        break;
                }
                await NotificationSound();
            }

            textBoxM.Text = initialTime[0];
            textBoxS.Text = initialTime[1];
            textBoxM.IsReadOnly = false;
            textBoxS.IsReadOnly = false;
            button.Content = "Start";

            if (AutoStartCheckBox.IsChecked == true)
            {
                switch (textBoxM.Name)
                {
                    case "PomodoroTextBoxM":
                        BreakTab.IsSelected = true;
                        break;
                    case "BreakTextBoxM":
                        PomodoroTab.IsSelected = true;
                        break;
                }
                (TimerState timerStateNew, Button buttonNew,
                TextBox textBoxMNew, TextBox textBoxSNew) = GetTimerData(textBoxM.Name == "PomodoroTextBoxM" ? "Break" : "Pomodoro");
                await PreStartTimer(buttonNew, textBoxMNew, textBoxSNew, timerStateNew);
            }
        }
    }


    private void TabOnClick(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is TabItem tabItem)
        {
            if (timerState.IsEnabled)
            {
                (TimerState timerState, Button button,
                TextBox textBoxM, TextBox textBoxS) = GetTimerData(Convert.ToString(tabItem.Header) == "Pomodoro" ? "Break" : "Pomodoro");
                timerState.Cts?.Cancel();
                timerState.Cts = null;
                timerState.IsPaused = false;
                timerState.IsEnabled = false;
                textBoxM.Text = timerState.InitialTime[0];
                textBoxS.Text = timerState.InitialTime[1];
                textBoxM.IsReadOnly = true;
                textBoxS.IsReadOnly = true;
                button.Content = "Start";
            }
        }
    }


    private async void ButtonPomodoroOnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn)
        {
            string? content = Convert.ToString(btn.Content);
            (TimerState timerState, Button button,
            TextBox textBoxM, TextBox textBoxS) = GetTimerData(btn.Name);
            switch (content)
            {
                case "Start":
                    await PreStartTimer(button, textBoxM, textBoxS, timerState);
                    break;
                case "Pause":
                    btn.Content = "Resume";
                    timerState.IsPaused = true;
                    break;
                case "Resume":
                    btn.Content = "Pause";
                    timerState.IsPaused = false;
                    break;
            }
        }
    }


    private void StopButtonOnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn)
        {
            (TimerState timerState, Button button,
            TextBox textBoxM, TextBox textBoxS) = GetTimerData(btn.Name);

            if (timerState.IsEnabled)
            {
                timerState.Cts?.Cancel();
                timerState.Cts = null;
                timerState.IsEnabled = false;
                textBoxM.Text = timerState.InitialTime[0];
                textBoxS.Text = timerState.InitialTime[1];
                textBoxM.IsReadOnly = false;
                textBoxS.IsReadOnly = false;
                button.Content = "Start";
            }
        }
    }


    private void BackgroundButtonOnClick(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (sender is Ellipse ellipse)
        {
            Avalonia.Media.IBrush? color = ellipse.Fill;
            if (color != null)
            {
                this.Background = color;
            }
        }
    }


    private void TextBoxOnInput(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key < Avalonia.Input.Key.D0 || e.Key > Avalonia.Input.Key.D9)
            {
                e.Handled = true; 
            }
    }
}
