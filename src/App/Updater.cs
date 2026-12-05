using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using BGCompanion;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// Updates the app from the latest GitHub release. The release must have a RolcsysTavern.zip asset with the
	/// built app (the GitHub Actions workflow in .github/workflows/release.yml makes it).
	/// Windows lets a running program rename its own files, so the old files are renamed to *.old, the new ones are
	/// copied in, and the app restarts. The *.old files are deleted on the next start.
	/// </summary>
	public static class Updater
	{
		/// <summary>GitHub "owner/repository" that publishes the releases.</summary>
		public const string Repository = "rolcsyvagyok/RolcsysTavern";

		private const string AssetName = "RolcsysTavern.zip";

		private static bool busy;

		public static string Status { get; private set; } = "not checked yet";

		/// <summary>A newer version found by the last check, or null.</summary>
		public static Version Available { get; private set; }

		public static DateTime LastCheck { get; private set; } = DateTime.MinValue;

		/// <summary>Release notes of the newer version found by the last check (from GitHub), or null.</summary>
		public static string AvailableNotes { get; private set; }

		public static bool Checking => busy;

		/// <summary>The notes of one version from the CHANGELOG built into the app (only the important changes).</summary>
		/// <summary>
		/// The latest release without GitHub's API: the "latest release" page redirects to its tag, the download sits
		/// at a fixed address, and the notes come from that version's CHANGELOG.md. Answers in the API's shape.
		/// </summary>
		private static async Task<string> FromWebPages()
		{
			using var noRedirect = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
			noRedirect.DefaultRequestHeaders.UserAgent.ParseAdd("RolcsysTavern/" + BGCompanionPlugin.PluginVersion);
			string tag;
			using (var latest = await noRedirect.GetAsync($"https://github.com/{Repository}/releases/latest").ConfigureAwait(false))
			{
				string location = latest.Headers.Location?.ToString() ?? "";
				int at = location.LastIndexOf("/tag/", StringComparison.Ordinal);
				if (at < 0)
				{
					throw new Exception("GitHub is busy right now, try again in a while");
				}
				tag = Uri.UnescapeDataString(location.Substring(at + 5));
			}
			string download = $"https://github.com/{Repository}/releases/download/{tag}/{AssetName}";
			var assets = new System.Collections.Generic.List<object>();
			using (var head = await noRedirect.SendAsync(new HttpRequestMessage(HttpMethod.Head, download)).ConfigureAwait(false))
			{
				// A ready download redirects to the file; 404 = still being built.
				if ((int)head.StatusCode >= 300 && (int)head.StatusCode < 400 || head.IsSuccessStatusCode)
				{
					assets.Add(new System.Collections.Generic.Dictionary<string, object> { ["name"] = AssetName, ["browser_download_url"] = download });
				}
			}
			string notes = null;
			try
			{
				using var plain = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
				string changelog = await plain.GetStringAsync($"https://raw.githubusercontent.com/{Repository}/{tag}/CHANGELOG.md").ConfigureAwait(false);
				notes = Section(changelog, ParseVersion(tag));
			}
			catch
			{
			}
			var release = new System.Collections.Generic.Dictionary<string, object> { ["tag_name"] = tag, ["body"] = notes ?? "", ["assets"] = assets.ToArray() };
			var sb = new System.Text.StringBuilder();
			BGCompanion.Json.Write(sb, release, 5);
			Log.Core.Info($"update check: GitHub's API is limiting requests, used the release pages ({tag})");
			return sb.ToString();
		}

		/// <summary>The lines of one version's section of a CHANGELOG.md.</summary>
		private static string Section(string changelog, Version version)
		{
			if (version == null)
			{
				return null;
			}
			string wanted = $"## {version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
			var lines = new System.Collections.Generic.List<string>();
			bool inside = false;
			foreach (string raw in changelog.Replace("\r\n", "\n").Split('\n'))
			{
				if (raw.StartsWith("## ", StringComparison.Ordinal))
				{
					if (inside)
					{
						break;
					}
					inside = raw.Trim() == wanted;
					continue;
				}
				if (inside && raw.Trim().Length > 0)
				{
					lines.Add(raw.TrimEnd());
				}
			}
			return lines.Count > 0 ? string.Join("\n", lines) : null;
		}

		public static string NotesFor(Version version)
		{
			try
			{
				using var stream = typeof(Updater).Assembly.GetManifestResourceStream("RolcsysTavern.CHANGELOG.md");
				if (stream == null)
				{
					return null;
				}
				using var reader = new StreamReader(stream);
				string wanted = $"## {version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
				var lines = new System.Collections.Generic.List<string>();
				bool inside = false;
				string line;
				while ((line = reader.ReadLine()) != null)
				{
					if (line.StartsWith("## ", StringComparison.Ordinal))
					{
						if (inside)
						{
							break;
						}
						inside = line.Trim() == wanted;
						continue;
					}
					if (inside && line.Trim().Length > 0)
					{
						lines.Add(line.Trim());
					}
				}
				return lines.Count == 0 ? null : string.Join("\n", lines);
			}
			catch
			{
				return null;
			}
		}

		public static string AppFolder => AppDomain.CurrentDomain.BaseDirectory;

		/// <summary>Removes files left over from the previous update.</summary>
		public static void CleanUp()
		{
			try
			{
				foreach (string f in Directory.GetFiles(AppFolder, "*.old", SearchOption.AllDirectories))
				{
					try
					{
						File.Delete(f);
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
		}

		/// <summary>Checks for a newer release. With install, downloads it, swaps the files and restarts.</summary>
		/// <returns>A message for the user, or null when there is nothing to say.</returns>
		public static async Task<string> CheckAsync(bool install, bool userAsked)
		{
			if (busy)
			{
				return userAsked ? "Already checking for updates." : null;
			}
			busy = true;
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
				using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
				client.DefaultRequestHeaders.UserAgent.ParseAdd("RolcsysTavern/" + BGCompanionPlugin.PluginVersion);
				client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
				// The check itself gives up after 15 seconds (the download may take longer).
				string json = null;
				bool limited = false;
				using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15)))
				{
					HttpResponseMessage answer;
					try
					{
						answer = await client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest", cts.Token).ConfigureAwait(false);
					}
					catch (TaskCanceledException)
					{
						throw new Exception("GitHub did not answer in time");
					}
					using (answer)
					{
						if (answer.StatusCode == HttpStatusCode.NotFound)
						{
							LastCheck = DateTime.Now;
							Available = null;
							Status = $"no update ({BGCompanionPlugin.PluginVersion} is the latest)";
							return userAsked ? "No update: you have the latest version." : null;
						}
						// GitHub's API allows 60 checks an hour per internet connection (shared by everyone behind it):
						// when it says no, ask the normal GitHub pages instead, which have no such limit.
						if ((int)answer.StatusCode == 403 || (int)answer.StatusCode == 429)
						{
							limited = true;
						}
						else
						{
							answer.EnsureSuccessStatusCode();
							json = await answer.Content.ReadAsStringAsync().ConfigureAwait(false);
						}
					}
				}
				if (limited)
				{
					json = await FromWebPages().ConfigureAwait(false);
				}
				if (!(MiniJson.Parse(json) is System.Collections.Generic.Dictionary<string, object> release))
				{
					throw new Exception("unexpected answer from GitHub");
				}
				string tag = release.TryGetValue("tag_name", out var t) ? t as string : null;
				Version latest = ParseVersion(tag);
				Version current = BGCompanionPlugin.PluginVersion;
				if (latest == null)
				{
					throw new Exception("release has no version tag");
				}
				LastCheck = DateTime.Now;
				Available = latest > current ? latest : null;
				AvailableNotes = Available == null ? null : (release.TryGetValue("body", out var body) ? (body as string)?.Trim() : null);
				if (latest <= current)
				{
					Status = $"no update: {current} is the latest";
					return userAsked ? $"No update: you have the latest version ({current})." : null;
				}
				string url = (release.TryGetValue("assets", out var a) && a is object[] assets ? assets : new object[0])
					.OfType<System.Collections.Generic.Dictionary<string, object>>()
					.Where(x => x.TryGetValue("name", out var n) && string.Equals(n as string, AssetName, StringComparison.OrdinalIgnoreCase))
					.Select(x => x.TryGetValue("browser_download_url", out var u) ? u as string : null)
					.FirstOrDefault();
				if (url == null)
				{
					Status = $"{latest} is out, but its download is not ready yet";
					return userAsked ? Status : null;
				}
				if (!install)
				{
					Status = $"{latest} is available";
					return $"Version {latest} is available.";
				}
				Log.Core.Info($"updating {current} -> {latest} from {url}");
				string temp = Path.Combine(Path.GetTempPath(), "RolcsysTavern-update-" + latest);
				string zip = temp + ".zip";
				if (Directory.Exists(temp))
				{
					Directory.Delete(temp, true);
				}
				using (var response = await client.GetAsync(url).ConfigureAwait(false))
				{
					response.EnsureSuccessStatusCode();
					using var fs = File.Create(zip);
					await response.Content.CopyToAsync(fs).ConfigureAwait(false);
				}
				ZipFile.ExtractToDirectory(zip, temp);
				string source = temp;
				if (!File.Exists(Path.Combine(source, "RolcsysTavern.exe")))
				{
					source = Directory.GetDirectories(temp).FirstOrDefault(d => File.Exists(Path.Combine(d, "RolcsysTavern.exe")))
						?? throw new Exception("RolcsysTavern.exe not found in the download");
				}
				Swap(source, AppFolder);
				try
				{
					File.Delete(zip);
					Directory.Delete(temp, true);
				}
				catch
				{
				}
				Status = $"updated to {latest}, restarting";
				Log.Core.Info($"updated to {latest}, restarting");
				return "restart:" + latest;
			}
			catch (Exception ex)
			{
				Status = "update check failed: " + ex.GetBaseException().Message;
				Log.Core.Warn(Status);
				return userAsked ? "Could not check for updates: " + ex.GetBaseException().Message : null;
			}
			finally
			{
				busy = false;
			}
		}

		private static void Swap(string from, string to)
		{
			// Each file replaced so far, and whether it had an old copy, so a failure halfway can be undone.
			var done = new System.Collections.Generic.List<(string Target, bool HadOld)>();
			try
			{
				foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
				{
					string rel = file.Substring(from.Length).TrimStart('\\', '/');
					string target = Path.Combine(to, rel);
					Directory.CreateDirectory(Path.GetDirectoryName(target));
					bool hadOld = File.Exists(target);
					if (hadOld)
					{
						string old = target + ".old";
						if (File.Exists(old))
						{
							File.Delete(old);
						}
						File.Move(target, old);
					}
					done.Add((target, hadOld));
					File.Copy(file, target);
				}
			}
			catch
			{
				// Put the old files back: a half-new app folder may not start, and then cannot update itself.
				foreach (var (target, hadOld) in done)
				{
					try
					{
						if (File.Exists(target))
						{
							File.Delete(target);
						}
						if (hadOld)
						{
							File.Move(target + ".old", target);
						}
					}
					catch (Exception ex)
					{
						Log.Core.Warn($"update: could not restore {target}: {ex.Message}");
					}
				}
				throw;
			}
		}

		public static void Restart()
		{
			Process.Start(new ProcessStartInfo(Path.Combine(AppFolder, "RolcsysTavern.exe"), "--updated") { UseShellExecute = false });
		}

		private static Version ParseVersion(string tag)
		{
			if (string.IsNullOrEmpty(tag))
			{
				return null;
			}
			string v = tag.TrimStart('v', 'V');
			return Version.TryParse(v, out var result) ? new Version(result.Major, result.Minor, Math.Max(0, result.Build)) : null;
		}
	}
}
