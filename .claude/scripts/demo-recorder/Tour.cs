using System;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Automation;

namespace CcmDemo
{
    // Scene "tour": still pictures of the app's own windows (clean view, settings, window picker, save-profile
    // dialog), driven through UI Automation. Each picture is taken from the window itself, never from the screen.
    internal sealed partial class Recorder
    {
        private const string DemoProcessFilter = "ccm-demo";

        private void SaveTour()
        {
            var app = AutomationElement.FromHandle(_appWindow);

            Focus(_windows[0]);
            WaitForApp(showing: true);
            Ui.Invoke(app, "Hide controls");
            Pump(0.7);
            SaveStill("app-clean-view");
            Ui.Invoke(app, "Show controls");
            Pump(0.5);

            Ui.Invoke(app, "Settings");
            var settings = WaitForWindow(() => Native.FindWindow(_app.Id, (title, _) => title == "Settings"), "the settings window");
            Pump(0.8);
            SaveWindow(settings, "settings-general");
            Ui.Select(AutomationElement.FromHandle(settings), "FocusNav");
            Pump(0.6);
            SaveWindow(settings, "settings-focus");
            Ui.Close(settings);
            Pump(0.6);

            Ui.Invoke(app, "Windows");
            var picker = WaitForWindow(() => Native.FindWindow(_app.Id, (title, _) => title == "Choose windows to share"), "the window picker");
            var pickerElement = AutomationElement.FromHandle(picker);
            Ui.SetValue(pickerElement, "SearchBox", DemoProcessFilter);
            Pump(2.0);
            EnsureOnlyDemoWindowsListed(pickerElement);
            SaveWindow(picker, "picker");

            Ui.Invoke(pickerElement, "Save as profile...");
            var saveDialog = WaitForWindow(() => Native.FindWindow(_app.Id, (title, _) => title == "Save profile"), "the save-profile dialog");
            Pump(0.8);
            SaveWindow(saveDialog, "profile-save");
            Ui.Close(saveDialog);
            Pump(0.5);
            Ui.Close(picker);
            Pump(0.5);
        }

        private void SaveWindow(IntPtr window, string name)
        {
            using var picture = Native.Capture(window);
            picture.Save(Path.Combine(_options.Output, name + ".png"), ImageFormat.Png);
        }

        // The picker lists every window open on this computer. The picture is published, so it may only be taken
        // once the search box has narrowed the list to the demo windows: no title of any other open window may be
        // readable anywhere in the picker.
        private void EnsureOnlyDemoWindowsListed(AutomationElement picker)
        {
            var ownProcesses = new[] { Environment.ProcessId, _app.Id };
            var otherTitles = Native.VisibleWindowTitles(ownProcesses).Where(title => title.Length >= 5).ToList();
            var shownTexts = Ui.AllNames(picker);
            var leaked = otherTitles.FirstOrDefault(title => shownTexts.Any(text => text.Contains(title, StringComparison.OrdinalIgnoreCase)));
            if (leaked != null)
                throw new InvalidOperationException("The picker still lists a window that is not a demo window; no picture was taken.");
            if (!shownTexts.Any(text => text.Contains(_windows[0].Text, StringComparison.Ordinal)))
                throw new InvalidOperationException("The picker does not list the demo windows; no picture was taken.");
        }
    }

    internal static class Ui
    {
        public static void Invoke(AutomationElement root, string name)
            => ((InvokePattern)Find(root, AutomationElement.NameProperty, name).GetCurrentPattern(InvokePattern.Pattern)).Invoke();

        public static void Select(AutomationElement root, string automationId)
            => ((SelectionItemPattern)Find(root, AutomationElement.AutomationIdProperty, automationId).GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        public static void SetValue(AutomationElement root, string automationId, string value)
            => ((ValuePattern)Find(root, AutomationElement.AutomationIdProperty, automationId).GetCurrentPattern(ValuePattern.Pattern)).SetValue(value);

        public static void Close(IntPtr window)
            => ((WindowPattern)AutomationElement.FromHandle(window).GetCurrentPattern(WindowPattern.Pattern)).Close();

        public static string[] AllNames(AutomationElement root)
            => root.FindAll(TreeScope.Descendants, Condition.TrueCondition)
                .Cast<AutomationElement>()
                .Select(element => element.Current.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToArray();

        private static AutomationElement Find(AutomationElement root, AutomationProperty property, string value)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < 6)
            {
                var element = root.FindFirst(TreeScope.Descendants, new PropertyCondition(property, value));
                if (element != null) return element;
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(100);
            }
            throw new InvalidOperationException($"Control '{value}' not found.");
        }
    }
}
