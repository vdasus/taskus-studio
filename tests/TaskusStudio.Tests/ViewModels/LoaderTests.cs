using System.IO.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaskusStudio.Model;
using TaskusStudio.ViewModels;

namespace TaskusStudio.Tests.ViewModels;

public class LoaderTests
{
    private const string TASK = "source:\n  type: excel\n  folder: in\nsink:\n  type: excel\n  folder: out\n  file: a.xlsx\n";

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void UnknownKeys_AreReported()
    {
        var vm = TestData.NewDocument();

        vm.LoadText(TASK.Replace("  folder: in\n", "  folder: in\n  bogus: 1\n") + "extra: 2\n", null).Should().BeTrue();

        vm.FileWarning.Should().Contain("source.bogus").And.Contain("extra");
        vm.Source.Field("folder")!.Text.Should().Be("in");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void UnknownSourceType_IsReported()
    {
        var vm = TestData.NewDocument();

        vm.LoadText(TASK.Replace("type: excel\n  folder: in", "type: ftp"), null);

        vm.FileWarning.Should().Contain("source.type: ftp");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Comments_GiveWarning()
    {
        var vm = TestData.NewDocument();

        vm.LoadText("# a note\n" + TASK, "task.yaml");

        vm.FileWarning.Should().Contain("comments");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void NoComments_NoWarning()
    {
        var vm = TestData.NewDocument();

        vm.LoadText($"{TaskusStudio.Model.TaskYaml.SchemaHeader}\n{TASK}", "task.yaml");

        vm.FileWarning.Should().BeNull();
        vm.FilePath.Should().Be("task.yaml");
        vm.IsDirty.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void BrokenYaml_KeepsDocument()
    {
        var vm = TestData.NewDocument();
        vm.LoadText(TASK, null);

        vm.LoadText("source: [", null).Should().BeFalse();

        vm.FileWarning.Should().StartWith("Cannot read the file");
        vm.Source.Field("folder")!.Text.Should().Be("in");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Edit_MarksDirty()
    {
        var vm = TestData.NewDocument();
        vm.LoadText(TASK, null);

        vm.Source.Field("folder")!.Text = "other";

        vm.IsDirty.Should().BeTrue();
        vm.YamlText.Should().Contain("folder: other");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Aliases_AreRejected()
    {
        var vm = TestData.NewDocument();
        var bomb = "a: &a [x, x, x, x, x, x, x, x, x, x]\nb: &b [*a, *a, *a, *a, *a, *a, *a, *a, *a, *a]\n" + TASK;

        vm.LoadText(bomb, "task.yaml").Should().BeFalse();

        vm.FileWarning.Should().Contain("aliases").And.Contain("line 2");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void NullValues_LoadAsEmpty()
    {
        var vm = TestData.NewDocument();

        vm.LoadText("source: { type: excel, folder: in, sheet: ~ }\nmap: { a: , b: ~ }\nsink: { type: excel, folder: out, file: a.xlsx }", null).Should().BeTrue();

        vm.MapEntries.Select(e => e.Template).Should().Equal("", "");
        vm.Source.Field("sheet")!.Text.Should().BeEmpty();
        vm.YamlText.Should().NotContain("~");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void SecondDocument_IsRefusedInsteadOfDropped()
    {
        var vm = TestData.NewDocument();

        vm.LoadText("source: { type: excel }\n---\nsource: { type: http }\n", null).Should().BeFalse();

        vm.FileWarning.Should().Contain("one YAML document");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void UnreadableSecretsFile_StudioStillStarts()
    {
        var fs = Substitute.For<IFileSystem>();
        var existing = OperatingSystem.IsWindows() ? ".sec" : ".yaml";
        fs.File.Exists(default!).ReturnsForAnyArgs(c => c.Arg<string>().EndsWith(existing));
        fs.File.ReadAllText(default!).ThrowsForAnyArgs(new UnauthorizedAccessException("denied"));
        fs.File.ReadAllBytes(default!).ThrowsForAnyArgs(new UnauthorizedAccessException("denied"));

        var vm = new MainViewModel(
            new AppSettings { SecretsPath = "/srv/secrets.yaml" }, Substitute.For<IDialogs>(), fs);

        vm.SecretsStatus.Should().Contain("Cannot read /srv/secrets.yaml").And.Contain("denied");
        vm.SecretNames.Should().BeEmpty();
    }

    [Theory]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    [InlineData("logExclude: ['Name, first']\n", "", "logExclude")]
    [InlineData("", "  overwrite: yes\n", "sink.overwrite")]
    [InlineData("", "  sheet: 'Data '\n", "sink.sheet")]
    [InlineData("logExclude: [email, code]\n", "  overwrite: true\n  sheet: Data\n", null)]
    public void ValueThatASaveWouldChange_GivesWarning(string run, string sink, string? path)
    {
        var vm = TestData.NewDocument();

        vm.LoadText(TASK + sink + run, null).Should().BeTrue();

        if (path is null)
            vm.FileWarning.Should().BeNull();
        else
            vm.FileWarning.Should().Contain($"cannot keep these values as written: {path}.");
    }
}
