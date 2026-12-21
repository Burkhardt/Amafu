// Exercise the standalone bootstrap against an isolated filesystem before OsLib configuration exists.
#pragma warning disable RAI001, RAI002, RAI003
namespace Amafu.Tests;

public sealed class ReconciliationTests
{
	private static string Configure(TestDirectory home, string cloud, string order = "['OneDrive']")
	{
		var directory = home.CreateDirectory(".config");
		var text = """
		{
		  // Keep user settings exactly, including JSON5 extensions.
		  TempDir: '~/custom-temp/',
		  LocalBackupDir: '~/custom-backup/',
		  SyncPropagationDelayMs: 12345,
		  Observers: [{ Name: 'Mine', Value: 0x10, }],
		  Cloud: CLOUD,
		  DefaultCloudOrder: ORDER,
		}
		""".Replace("CLOUD", cloud).Replace("ORDER", order);
		File.WriteAllText(Path.Combine(directory, "RAIkeep.json5"), text);
		return text;
	}

	[Fact]
	public void PersonalSelectionIsAutomaticLongestThenHighestNumber_AndOverrideRetainsCorporate()
	{
		using var home = new TestDirectory();
		foreach (var name in new[] { "OneDrive", "OneDrive-Personal", "OneDrive-Personal(2)", "OneDrive-Personal(9)", "OneDrive-Contoso" })
			home.CreateDirectory("Library", "CloudStorage", name);
		var runtime = TestRuntime.Create(home.FullPath);
		var result = CloudStorageDetector.Detect(runtime);
		Assert.Equal(["OneDrive", "OneDriveContoso"], result.Providers.Select(p => p.Name));
		Assert.EndsWith("OneDrive-Personal(9)", result.Providers[0].RootPath);
		var selected = CloudStorageDetector.Detect(runtime, "OneDrive-Personal");
		Assert.EndsWith("OneDrive-Personal", selected.Providers[0].RootPath);
		Assert.Equal(2, selected.Providers.Count);
		Assert.Equal(4, AmafuApplication.Run(["detect", "--onedrive-personal", "missing"], runtime));
		Assert.False(Directory.Exists(Path.Combine(home.FullPath, ".CloudStorage")));
	}

	[Fact]
	public void ValidConfiguredSelectionWinsOverLongerFolder()
	{
		using var home = new TestDirectory();
		home.CreateDirectory("Library", "CloudStorage", "OneDrive-Personal");
		home.CreateDirectory("Library", "CloudStorage", "OneDrive-Personal(99)");
		Configure(home, "{OneDrive: '~/Library/CloudStorage/OneDrive-Personal/'}");
		var result = CloudStorageDetector.Detect(TestRuntime.Create(home.FullPath));
		Assert.EndsWith("OneDrive-Personal", Assert.Single(result.Providers).RootPath);
	}

	[Fact]
	public void PreviewWritesNothing_ApplyBacksUpAndPreservesSettingsAndOrder()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		home.CreateDirectory("Library", "CloudStorage", "OneDrive-Personal");
		home.CreateDirectory("Library", "CloudStorage", "GoogleDrive-yebo@umshadisi.com", "My Drive");
		var original = Configure(home, "{OneDrive: '~/Library/CloudStorage/OneDrive-Personal/'}");
		var output = new StringWriter();
		var runtime = TestRuntime.Create(home.FullPath, output: output);
		Assert.Equal(0, AmafuApplication.Run(["reconcile"], runtime));
		Assert.Equal(original, File.ReadAllText(runtime.ConfigurationFile));
		Assert.False(Directory.Exists(Path.Combine(home.FullPath, ".CloudStorage")));
		Assert.Single(Directory.GetFiles(Path.GetDirectoryName(runtime.ConfigurationFile)!));
		Assert.Contains("GoogleDriveYebo", output.ToString());
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		var updated = File.ReadAllText(runtime.ConfigurationFile);
		Assert.Contains("TempDir: '~/custom-temp/'", updated);
		Assert.Contains("Observers: [{ Name: 'Mine', Value: 0x10, }]", updated);
		Assert.Contains("SyncPropagationDelayMs: 12345", updated);
		Assert.Contains("[\"OneDrive\", \"GoogleDriveYebo\"]", updated);
		Assert.Equal("~/.CloudStorage/OneDrive/", new ConfigurationDocument(updated).CloudPaths()["OneDrive"]);
		var backup = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(runtime.ConfigurationFile)!, "*.before-reconcile-*"));
		Assert.Equal(original, File.ReadAllText(backup));
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		Assert.Equal(updated, File.ReadAllText(runtime.ConfigurationFile));
		Assert.Single(Directory.GetFiles(Path.GetDirectoryName(runtime.ConfigurationFile)!, "*.before-reconcile-*"));
	}

	[Fact]
	public void ExplicitPersonalSwitchCanRepointOnlyTheConfiguredLink()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		var oldRoot = home.CreateDirectory("Library", "CloudStorage", "OneDrive-Personal");
		var nextRoot = home.CreateDirectory("Library", "CloudStorage", "OneDrive-Personal(2)");
		home.CreateDirectory(".CloudStorage");
		var alias = Path.Combine(home.FullPath, ".CloudStorage", "OneDrive");
		Directory.CreateSymbolicLink(alias, oldRoot);
		Configure(home, "{OneDrive: '~/.CloudStorage/OneDrive/'}");
		File.WriteAllText(Path.Combine(oldRoot, "keep.txt"), "keep");
		var runtime = TestRuntime.Create(home.FullPath);
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--onedrive-personal", "OneDrive-Personal(2)"], runtime));
		Assert.Equal(oldRoot, new DirectoryInfo(alias).LinkTarget);
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply", "--onedrive-personal", "OneDrive-Personal(2)"], runtime));
		Assert.Equal(CloudStorageDetector.CanonicalDirectory(nextRoot), new DirectoryInfo(alias).LinkTarget);
		Assert.Equal("keep", File.ReadAllText(Path.Combine(oldRoot, "keep.txt")));
	}

	[Fact]
	public void ConflictPreventsBackupsLinksAndConfigWrites()
	{
		using var home = new TestDirectory();
		home.CreateDirectory("Library", "CloudStorage", "GoogleDrive-yebo@umshadisi.com", "My Drive");
		home.CreateDirectory(".CloudStorage", "GoogleDriveYebo");
		var original = Configure(home, "{}", "[]");
		var runtime = TestRuntime.Create(home.FullPath);
		Assert.Equal(4, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		Assert.Equal(original, File.ReadAllText(runtime.ConfigurationFile));
		Assert.Single(Directory.GetFiles(Path.GetDirectoryName(runtime.ConfigurationFile)!));
	}

	[Fact]
	public void ParserPreservesNestedUnrelatedTextAndRejectsAmbiguousDuplicateKeys()
	{
		var doc = new ConfigurationDocument("{ Cloud: {'GoogleDrive': '~/a\\x20b/'}, /*keep*/ Other: [NaN, {x:'}'}], }");
		Assert.Equal("~/a b/", doc.CloudPaths()["GoogleDrive"]);
		var result = doc.Rewrite(new Dictionary<string, string> { ["GoogleDrive"] = "~/.CloudStorage/GoogleDrive/" }, ["GoogleDrive"]);
		Assert.Contains("/*keep*/ Other: [NaN, {x:'}'}]", result);
		Assert.Contains("DefaultCloudOrder", result);
		Assert.Throws<IOException>(() => new ConfigurationDocument("{Cloud:{},Cloud:{}}"));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void RoleShortcutsWinAcrossInitAndReconcile(bool mac)
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		var runtime = TestRuntime.Create(home.FullPath, mac ? AmafuPlatform.MacOS : AmafuPlatform.Linux);
		var external = home.CreateDirectory("Volumes", "8TBRAID1", "SyncRootMedia");
		var shortcut = Path.Combine(home.CreateDirectory(".CloudStorage"), "SyncRootMedia");
		Directory.CreateSymbolicLink(shortcut, external);
		home.CreateDirectory("ServerData", "SyncRootMedia");
		home.CreateDirectory("ServerData", "SyncRootData");
		home.CreateDirectory("Library", "CloudStorage", "OneDrive");
		foreach (var name in new[] { "DropboxData", "DropboxMedia" })
			if (mac) home.CreateDirectory("Library", "CloudStorage", "Dropbox-Personal", name);
			else home.CreateDirectory("ServerData", name);

		Assert.Equal(0, AmafuApplication.Run(["detect", "--json"], runtime));
		using var report = System.Text.Json.JsonDocument.Parse(runtime.Output.ToString()!);
		var roles = new Dictionary<string, string> {
			["LiveDataCloud"] = "SyncRootData", ["LiveMediaCloud"] = "SyncRootMedia",
			["TestDataCloud"] = "DropboxData", ["TestMediaCloud"] = "DropboxMedia"
		};
		foreach (var (key, value) in roles) Assert.Equal(value, report.RootElement.GetProperty(key).GetString());
		Assert.Equal(0, AmafuApplication.Run(["init", "--create-links"], runtime));
		Assert.Equal(external, new DirectoryInfo(shortcut).LinkTarget);
		void Verify()
		{
			var doc = new ConfigurationDocument(File.ReadAllText(runtime.ConfigurationFile));
			Assert.Equal(["SyncRootData", "SyncRootMedia"], doc.Order().Take(2));
			Assert.Equal("~/.CloudStorage/SyncRootMedia/", doc.CloudPaths()["SyncRootMedia"]);
			foreach (var (key, value) in roles) Assert.Equal(value, doc.Setting(key));
			Assert.Equal(external, new DirectoryInfo(shortcut).LinkTarget);
		}
		Verify();
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		Verify();
		var first = File.ReadAllText(runtime.ConfigurationFile);
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		Assert.Equal(first, File.ReadAllText(runtime.ConfigurationFile));
	}

	[Fact]
	public void ReconcilePreservesCustomRolesAndFillsOnlyMissingLiveRoles()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		var runtime = TestRuntime.Create(home.FullPath);
		home.CreateDirectory(".config");
		foreach (var name in new[] { "SyncRootData", "SyncRootMedia", "DropboxData", "DropboxMedia" })
			home.CreateDirectory("ServerData", name);
		File.WriteAllText(runtime.ConfigurationFile, """
			{Cloud:{Personal:'~/personal/', Archive:'~/archive/'}, DefaultCloudOrder:['Personal'],
			 LiveDataCloud:'Personal', TestMediaCloud:'Archive', TestCloud:'ignored'}
			""");
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		var doc = new ConfigurationDocument(File.ReadAllText(runtime.ConfigurationFile));
		Assert.Equal("Personal", doc.Setting("LiveDataCloud"));
		Assert.Equal("SyncRootMedia", doc.Setting("LiveMediaCloud"));
		Assert.Equal("Archive", doc.Setting("TestMediaCloud"));
		Assert.Null(doc.OptionalSetting("TestDataCloud"));
		Assert.Equal(["SyncRootData", "SyncRootMedia", "Personal"], doc.Order().Take(3));
	}

	[Fact]
	public void ExistingExternalLinkOverridesOlderConfiguredPathWithoutRepointing()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		var runtime = TestRuntime.Create(home.FullPath);
		home.CreateDirectory("Library", "CloudStorage", "SyncRootMedia");
		var external = home.CreateDirectory("Volumes", "HDD5", "SyncRootMedia");
		var link = Path.Combine(home.CreateDirectory(".CloudStorage"), "SyncRootMedia");
		Directory.CreateSymbolicLink(link, external);
		Configure(home, "{SyncRootMedia:'~/Library/CloudStorage/SyncRootMedia/'}", "[]");
		Assert.Equal(0, AmafuApplication.Run(["reconcile", "--apply"], runtime));
		Assert.Equal(external, new DirectoryInfo(link).LinkTarget);
		Assert.Equal("~/.CloudStorage/SyncRootMedia/", new ConfigurationDocument(File.ReadAllText(runtime.ConfigurationFile)).CloudPaths()["SyncRootMedia"]);
	}

	[Fact]
	public void PersonalDrivesDoNotImplyRolesAndLegacyDropboxNeedsConfirmedData()
	{
		using var home = new TestDirectory();
		var runtime = TestRuntime.Create(home.FullPath);
		foreach (var vendor in new[] { "OneDrive", "ICloudDrive", "GoogleDrive", "Dropbox" })
			home.CreateDirectory("Library", "CloudStorage", vendor);
		Assert.Equal(0, AmafuApplication.Run(["init"], runtime));
		var doc = new ConfigurationDocument(File.ReadAllText(runtime.ConfigurationFile));
		foreach (var key in new[] { "LiveDataCloud", "LiveMediaCloud", "TestDataCloud", "TestMediaCloud" })
			Assert.Null(doc.OptionalSetting(key));
		var report = CloudRoleReport.Read(runtime, CloudStorageDetector.Detect(runtime).Providers);
		Assert.Null(report.LiveCloud);
		Assert.Null(report.TestCloud);
		using var legacy = new TestDirectory();
		legacy.CreateDirectory("Library", "CloudStorage", "Dropbox", "DropboxData");
		var old = TestRuntime.Create(legacy.FullPath);
		Assert.Equal(0, AmafuApplication.Run(["init"], old));
		Assert.Equal("Dropbox", new ConfigurationDocument(File.ReadAllText(old.ConfigurationFile)).Setting("TestDataCloud"));
	}

	[Fact]
	public void StandardMacLocationsAndDuplicatedGoogleAliasesRespectUserChoice()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Symlinks require Windows developer mode.");
		using var home = new TestDirectory();
		var data = home.CreateDirectory("Library", "CloudStorage", "SyncRootData");
		home.CreateDirectory("ServerData", "SyncRootData");
		var media = home.CreateDirectory("Shared", "ServerData", "SyncRootMedia");
		var google = home.CreateDirectory("Shared", "ServerData", "GDriveData");
		home.CreateDirectory("Library", "CloudStorage", "GoogleDrive-rainer@example.org", "My Drive");
		foreach (var alias in new[] { "GoogleDrive", "GoogleDriveRainer" })
			Directory.CreateSymbolicLink(Path.Combine(home.CreateDirectory(".CloudStorage"), alias), google);
		var runtime = TestRuntime.Create(home.FullPath);
		var providers = CloudStorageDetector.Detect(runtime).Providers;
		Assert.Equal([data, media], providers.Take(2).Select(p => p.RootPath));
		Assert.Equal(0, AmafuApplication.Run(["init", "--create-links"], runtime));
		Assert.Equal(0, AmafuApplication.Run(["reconcile"], runtime));
	}

	[Fact]
	public void LinuxConfigurationWinsOverServerFallbackAndExplicitRolesSurvive()
	{
		using var home = new TestDirectory();
		var runtime = TestRuntime.Create(home.FullPath, AmafuPlatform.Linux);
		var configured = home.CreateDirectory("mounted", "data");
		home.CreateDirectory("ServerData", "SyncRootData");
		home.CreateDirectory("ServerData", "SyncRootMedia");
		home.CreateDirectory(".config");
		File.WriteAllText(runtime.ConfigurationFile, """
			{Cloud:{SyncRootData:'~/mounted/data',A:'~/a',B:'~/b',C:'~/c',D:'~/d'},
			 LiveDataCloud:'A', LiveMediaCloud:'B', TestDataCloud:'C', TestMediaCloud:'D'}
			""");
		var providers = CloudStorageDetector.Detect(runtime).Providers;
		Assert.Equal(configured, providers.First(p => p.Name == "SyncRootData").RootPath);
		Assert.Equal(0, AmafuApplication.Run(["detect", "--json"], runtime));
		using var json = System.Text.Json.JsonDocument.Parse(runtime.Output.ToString()!);
		var keys = new[] { "LiveDataCloud", "LiveMediaCloud", "TestDataCloud", "TestMediaCloud" };
		Assert.Equal(["A", "B", "C", "D"], keys.Select(k => json.RootElement.GetProperty(k).GetString()));
		Assert.Equal(0, AmafuApplication.Run(["reconcile"], runtime));
		var preview = runtime.Output.ToString()!;
		foreach (var setting in new[] { "LiveDataCloud:'A'", "LiveMediaCloud:'B'", "TestDataCloud:'C'", "TestMediaCloud:'D'" })
			Assert.Contains(setting, preview);
	}
}
#pragma warning restore RAI001, RAI002, RAI003
