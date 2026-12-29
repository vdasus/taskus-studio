using System.IO.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaskusStudio.Model;
using TaskusStudio.ViewModels;

namespace TaskusStudio.Tests.ViewModels;

public class RunAndSaveTests
{
    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Priority", "High")]
    public async Task Validate_WhileDryRunWaits_DoesNotStartSecondRun()
    {
        using var temp = new TempFolder();
        var dialogs = Substitute.For<IDialogs>();
        var confirm = new TaskCompletionSource<bool>();
        dialogs.ConfirmAsync(default!, default!).ReturnsForAnyArgs(confirm.Task);
        var vm = new MainViewModel(new AppSettings(), dialogs, new FileSystem());
        vm.LoadText(TestData.Template("postgres-to-excel"), null);
        vm.Source.Field("query")!.Text = "delete from clients"; // the dry run stops at the confirmation
        var task = Path.Combine(temp.Path, "task.yaml");
        File.WriteAllText(task, vm.YamlText);
        vm.OpenFile(task);
        vm.Settings.TaskusPath = task; // exists; never started in this test

        var dryRun = vm.DryRunCommand.ExecuteAsync(null);
        await vm.ValidateWithTaskusCommand.ExecuteAsync(null);

        vm.IsRunning.Should().BeTrue();
        vm.Output.Should().BeEmpty("the second run must not clear the output or start taskus");
        confirm.SetResult(false);
        await dryRun;
        vm.IsRunning.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public async Task Save_ReadBackFails_ReportsInsteadOfThrowing()
    {
        var fs = Substitute.For<IFileSystem>();
        fs.File.ReadAllText(default!).ThrowsForAnyArgs(new IOException("share violation"));
        var dialogs = Substitute.For<IDialogs>();
        dialogs.SaveTaskFileAsync(default!).ReturnsForAnyArgs("/tasks/task.yaml");
        dialogs.ConfirmAsync(default!, default!).ReturnsForAnyArgs(true);
        var vm = new MainViewModel(new AppSettings(), dialogs, fs);
        vm.LoadText(TestData.Template("postgres-to-excel"), null);

        var saved = await vm.SaveAsAsync();

        saved.Should().BeFalse();
        fs.File.Received().WriteAllText("/tasks/task.yaml", vm.YamlText);
        vm.FileWarning.Should().Contain("Cannot save").And.Contain("share violation");
        vm.FilePath.Should().BeNull();
    }

    [Theory]
    [Trait("Category", "Integration")]
    [Trait("Priority", "High")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_FileChangedOnDisk_AsksFirst(bool overwrite)
    {
        using var temp = new TempFolder();
        var dialogs = Substitute.For<IDialogs>();
        dialogs.ConfirmAsync(default!, default!).ReturnsForAnyArgs(overwrite);
        var vm = new MainViewModel(new AppSettings(), dialogs, new FileSystem());
        var task = Path.Combine(temp.Path, "task.yaml");
        File.WriteAllText(task, "source:\n  type: excel\n  folder: in\nsink:\n  type: excel\n  folder: out\n  file: a.xlsx\n");
        vm.OpenFile(task);
        vm.Run.Field("name")!.Text = "first";
        (await vm.SaveAsync()).Should().BeTrue();
        await dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!);

        File.AppendAllText(task, "# edited elsewhere\n");
        vm.Run.Field("name")!.Text = "second";
        var saved = await vm.SaveAsync();

        saved.Should().Be(overwrite);
        vm.IsDirty.Should().Be(!overwrite);
        File.ReadAllText(task).Contains("# edited elsewhere").Should().Be(!overwrite);
        await dialogs.Received(1).ConfirmAsync("File changed on disk", Arg.Any<string>());
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("/etc/taskus/secrets.sec", "/etc/taskus/secrets.yaml")]
    [InlineData("/etc/taskus/my.yml", "/etc/taskus/my.yml")]
    public void Settings_ProtectedSecretsName_BecomesThePlainName(string typed, string expected)
    {
        var settings = new AppSettings();

        new SettingsViewModel(settings) { SecretsPath = typed }.Apply();

        settings.SecretsPath.Should().Be(expected);
    }
}
