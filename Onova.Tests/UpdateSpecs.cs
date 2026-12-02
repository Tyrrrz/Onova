using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Onova.Tests.Utils;
using PowerKit;
using PowerKit.Extensions;
using Assembly = System.Reflection.Assembly;
using AssemblyMetadata = Onova.Models.AssemblyMetadata;

namespace Onova.Tests;

public partial class UpdateSpecs : IDisposable
{
    private TempDirectory TempDir { get; } = TempDirectory.Create();

    public void Dispose()
    {
        for (var retriesRemaining = 5; ; retriesRemaining--)
        {
            try
            {
                Directory.Delete(TempDir.Path, true);
                break;
            }
            catch (DirectoryNotFoundException)
            {
                break;
            }
            catch (UnauthorizedAccessException) when (retriesRemaining > 0)
            {
                Thread.Sleep(1000);
            }
        }
    }

    [Test]
    public async Task I_can_check_for_updates_and_get_a_higher_version_if_it_is_available()
    {
        // Arrange
        var updatee = new AssemblyMetadata(
            "TestUpdatee",
            Version.Parse("1.0"),
            Assembly.GetExecutingAssembly().Location
        );

        // Cleanup storage directory (TODO: move this to API)
        Directory.TryDelete(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Onova",
                updatee.Name
            ),
            true
        );

        var availableVersions = new[]
        {
            Version.Parse("1.0"),
            Version.Parse("2.0"),
            Version.Parse("3.0"),
        };

        using var updateManager = new UpdateManager(
            updatee,
            new FakePackageResolver(availableVersions),
            new FakePackageExtractor()
        );

        // Act
        var result = await updateManager.CheckForUpdatesAsync();

        // Assert
        result.CanUpdate.Should().BeTrue();
        result.Versions.Should().BeEquivalentTo(availableVersions);
        result.LastVersion.Should().Be(Version.Parse("3.0"));
    }

    [Test]
    public async Task I_can_check_for_updates_and_get_nothing_if_there_is_no_higher_version_available()
    {
        // Arrange
        var updatee = new AssemblyMetadata(
            "TestUpdatee",
            Version.Parse("3.0"),
            Assembly.GetExecutingAssembly().Location
        );

        // Cleanup storage directory (TODO: move this to API)
        Directory.TryDelete(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Onova",
                updatee.Name
            ),
            true
        );

        var availableVersions = new[]
        {
            Version.Parse("1.0"),
            Version.Parse("2.0"),
            Version.Parse("3.0"),
        };

        using var updateManager = new UpdateManager(
            updatee,
            new FakePackageResolver(availableVersions),
            new FakePackageExtractor()
        );

        // Act
        var result = await updateManager.CheckForUpdatesAsync();

        // Assert
        result.CanUpdate.Should().BeFalse();
        result.Versions.Should().BeEquivalentTo(availableVersions);
        result.LastVersion.Should().Be(updatee.Version);
    }

    [Test]
    public async Task I_can_check_for_updates_and_get_nothing_if_the_package_source_contains_no_packages()
    {
        // Arrange
        var updatee = new AssemblyMetadata(
            "TestUpdatee",
            Version.Parse("1.0"),
            Assembly.GetExecutingAssembly().Location
        );

        // Cleanup storage directory (TODO: move this to API)
        Directory.TryDelete(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Onova",
                updatee.Name
            ),
            true
        );

        var availableVersions = Array.Empty<Version>();

        using var updateManager = new UpdateManager(
            updatee,
            new FakePackageResolver(availableVersions),
            new FakePackageExtractor()
        );

        // Act
        var result = await updateManager.CheckForUpdatesAsync();

        // Assert
        result.CanUpdate.Should().BeFalse();
        result.Versions.Should().BeEmpty();
        result.LastVersion.Should().BeNull();
    }

    [Test]
    public async Task I_can_prepare_an_update_so_that_it_can_be_installed()
    {
        // Arrange
        var updatee = new AssemblyMetadata(
            "TestUpdatee",
            Version.Parse("1.0"),
            Assembly.GetExecutingAssembly().Location
        );

        // Cleanup storage directory (TODO: move this to API)
        Directory.TryDelete(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Onova",
                updatee.Name
            ),
            true
        );

        var availableVersions = new[]
        {
            Version.Parse("1.0"),
            Version.Parse("2.0"),
            Version.Parse("3.0"),
        };

        using var updateManager = new UpdateManager(
            updatee,
            new FakePackageResolver(availableVersions),
            new FakePackageExtractor()
        );

        var version = Version.Parse("2.0");

        // Act
        await updateManager.PrepareUpdateAsync(version);

        // Assert
        updateManager.IsUpdatePrepared(version).Should().BeTrue();
    }

    [Test]
    public async Task I_can_get_a_list_of_updates_which_are_already_prepared_to_install()
    {
        // Arrange
        var updatee = new AssemblyMetadata(
            "TestUpdatee",
            Version.Parse("1.0"),
            Assembly.GetExecutingAssembly().Location
        );

        // Cleanup storage directory (TODO: move this to API)
        Directory.TryDelete(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Onova",
                updatee.Name
            ),
            true
        );

        var availableVersions = new[]
        {
            Version.Parse("1.0"),
            Version.Parse("2.0"),
            Version.Parse("3.0"),
        };

        using var manager = new UpdateManager(
            updatee,
            new FakePackageResolver(availableVersions),
            new FakePackageExtractor()
        );

        var expectedPreparedUpdateVersions = new[] { Version.Parse("1.0"), Version.Parse("3.0") };

        foreach (var version in expectedPreparedUpdateVersions)
            await manager.PrepareUpdateAsync(version);

        // Act
        var preparedUpdateVersions = manager.GetPreparedUpdates();

        // Assert
        preparedUpdateVersions.Should().BeEquivalentTo(expectedPreparedUpdateVersions);
    }

    [Test, Timeout(10000), Skip("Needs rework to work on CI")]
    public async Task I_can_install_an_update_after_preparing_it(
        CancellationToken cancellationToken
    )
    {
        // Arrange
        using var dummy = new DummyEnvironment(Path.Combine(TempDir.Path, "Dummy"));

        var baseVersion = Version.Parse("1.0.0.0");

        var availableVersions = new[]
        {
            Version.Parse("1.0.0.0"),
            Version.Parse("2.0.0.0"),
            Version.Parse("3.0.0.0"),
        };

        var expectedFinalVersion = Version.Parse("3.0.0.0");

        dummy.Setup(baseVersion, availableVersions);

        // Assert (current version)
        var oldVersion = Version.Parse(await dummy.RunDummyAsync(["version"], cancellationToken));
        oldVersion.Should().Be(baseVersion);

        // Act
        await dummy.RunDummyAsync(["update"], cancellationToken);

        await Task.Delay(1000, cancellationToken); // wait for updater to start
        await dummy.WaitUntilUpdaterExitsAsync(cancellationToken);
        Console.WriteLine(dummy.GetLastUpdaterLogs());

        // Assert (version after update)
        var newVersion = Version.Parse(await dummy.RunDummyAsync(["version"], cancellationToken));
        newVersion.Should().Be(expectedFinalVersion);
    }

    [Test, Timeout(10000), Skip("Needs rework to work on CI")]
    public async Task I_can_install_an_update_after_preparing_it_and_have_the_application_restarted_automatically(
        CancellationToken cancellationToken
    )
    {
        // Arrange
        using var dummy = new DummyEnvironment(Path.Combine(TempDir.Path, "Dummy"));

        var baseVersion = Version.Parse("1.0.0.0");

        var availableVersions = new[]
        {
            Version.Parse("1.0.0.0"),
            Version.Parse("2.0.0.0"),
            Version.Parse("3.0.0.0"),
        };

        var expectedFinalVersion = Version.Parse("3.0.0.0");

        dummy.Setup(baseVersion, availableVersions);

        // Act
        var args = new[] { "update-and-restart", "with", "extra", "arguments" };
        await dummy.RunDummyAsync(args, cancellationToken);

        await Task.Delay(1000, cancellationToken); // wait for updater to start
        await dummy.WaitUntilUpdaterExitsAsync(cancellationToken);
        Console.WriteLine(dummy.GetLastUpdaterLogs());

        // Wait until updatee has been ran a second time (we don't control this)
        while (!dummy.GetLastRunArguments(expectedFinalVersion).Any())
            await Task.Delay(100);

        // Assert
        dummy.GetLastRunArguments(expectedFinalVersion).Should().BeEquivalentTo(args);
    }
}
