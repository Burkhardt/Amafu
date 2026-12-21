namespace Amafu;

/// <summary>Read-only role diagnostics in the standalone configuration bootstrapper.</summary>
internal sealed record CloudRoleReport(string? LiveCloud, string? TestCloud, IReadOnlyList<string> Warnings,
	string? LiveMediaCloud = null, string? TestMediaCloud = null)
{
	internal static CloudRoleReport Discover(IReadOnlyList<DetectedCloudProvider> providers)
	{
		string? Found(string name) => providers.FirstOrDefault(p => p.Name == name)?.Name;
		var test = Found("DropboxData");
		if (test is null && providers.FirstOrDefault(p => p.Name == "Dropbox") is { } legacy
			&& Path.GetFileName(CloudStorageDetector.CanonicalDirectory(legacy.RootPath)) == "DropboxData")
			test = legacy.Name;
		return new(Found("SyncRootData"), test, [], Found("SyncRootMedia"), Found("DropboxMedia"));
	}

	internal static CloudRoleReport Read(AmafuRuntime runtime, IReadOnlyList<DetectedCloudProvider> providers)
	{
		var detected = Discover(providers);
		if (!File.Exists(runtime.ConfigurationFile)) return detected;
		var document = new ConfigurationDocument(File.ReadAllText(runtime.ConfigurationFile));
		var configured = Evaluate(document, runtime.HomeDirectory);
		// DefaultCloudOrder is a legacy lookup fallback, never evidence for a role.
		return configured with {
			LiveCloud = document.OptionalSetting("LiveDataCloud") ?? document.OptionalSetting("LiveCloud") ?? detected.LiveCloud,
			LiveMediaCloud = configured.LiveMediaCloud ?? detected.LiveMediaCloud
		};
	}

	internal static CloudRoleReport Evaluate(ConfigurationDocument document, string home)
	{
		var roots = document.CloudPaths();
		document.ValidateRoles();
		var live = document.RoleProvider("LiveDataCloud");
		var test = document.RoleProvider("TestDataCloud");
		var warnings = new List<string>();
		if (test is not null && test == live) warnings.Add("TestCloud equals LiveCloud; test and live storage are not separated.");
		if (test is not null && live is not null && roots.TryGetValue(live, out var liveRoot))
		{
			string Normalize(string path) => Path.TrimEndingDirectorySeparator(CloudStorageDetector.CanonicalDirectory(
				path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(home, path[2..]) : path)) + Path.DirectorySeparatorChar;
			var l = Normalize(liveRoot);
			var t = Normalize(roots[test]);
			var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
			if (l.StartsWith(t, comparison) || t.StartsWith(l, comparison))
				warnings.Add("LiveCloud and TestCloud roots overlap: one is equal to or nested inside the other.");
		}
		return new(live, test, warnings, document.OptionalSetting("LiveMediaCloud"), document.OptionalSetting("TestMediaCloud"));
	}
}
