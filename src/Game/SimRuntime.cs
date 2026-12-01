using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using BGCompanion;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Sets up what the battle simulator needs, on the player's PC, at run time:
	/// Node.js (official build from nodejs.org, only node.exe is kept) and Firestone's open-source simulator
	/// (@firestone-hs/simulate-bgs-battle, MIT) with its dependencies, straight from the npm registry.
	/// Nothing of theirs ships inside our installer. Checked against the published hashes before use.
	/// </summary>
	public static class SimRuntime
	{
		public const string SimPackage = "@firestone-hs/simulate-bgs-battle";

		private const string NodeVersion = "v22.11.0";

		private static readonly string Registry = Environment.GetEnvironmentVariable("TAVERN_NPM_REGISTRY") ?? "https://registry.npmjs.org/";

		private const int MaxPackages = 400;

		public static string Folder => Path.Combine(Hearthstone_Deck_Tracker.Config.AppDataPath, "sim");

		public static string NodeExe => Path.Combine(Folder, "node", "node.exe");

		public static string AppDir => Path.Combine(Folder, "app");

		public static string RunnerPath => Path.Combine(AppDir, "runner.js");

		private static string InstalledFile => Path.Combine(AppDir, "installed.txt");

		private static string LastCheckFile => Path.Combine(Folder, "last-check.txt");

		public static string Status { get; private set; } = "not set up yet";

		public static bool Busy { get; private set; }

		public static bool Ready => File.Exists(NodeExe) && File.Exists(RunnerPath) && InstalledVersion != null;

		public static string InstalledVersion
		{
			get
			{
				try
				{
					return File.Exists(InstalledFile) ? File.ReadAllText(InstalledFile).Trim() : null;
				}
				catch
				{
					return null;
				}
			}
		}

		/// <summary>Raised (on a worker thread) after the simulator files were replaced, so a running simulator restarts.</summary>
		public static event Action Installed;

		private static HttpClient client;

		private static HttpClient Http
		{
			get
			{
				if (client == null)
				{
					ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
					client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate })
					{
						Timeout = TimeSpan.FromMinutes(3)
					};
					client.DefaultRequestHeaders.UserAgent.ParseAdd("RolcsysTavern/" + BGCompanionPlugin.PluginVersion);
				}
				return client;
			}
		}

		/// <summary>
		/// Makes sure Node and the simulator are there; with <paramref name="checkForUpdate"/> also installs a newer
		/// simulator when one was published (at most once a day unless forced). Never throws.
		/// </summary>
		public static async Task<bool> EnsureAsync(bool checkForUpdate, bool force = false)
		{
			if (Busy)
			{
				return false;
			}
			Busy = true;
			try
			{
				Directory.CreateDirectory(Folder);
				if (!File.Exists(NodeExe))
				{
					await InstallNodeAsync();
				}
				string installed = InstalledVersion;
				bool due = force || installed == null || (checkForUpdate && CheckDue());
				if (due)
				{
					Status = "checking for simulator updates...";
					var meta = await PackumentAsync(SimPackage);
					string latest = DistTag(meta, "latest");
					File.WriteAllText(LastCheckFile, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
					if (latest == null)
					{
						throw new Exception("the npm registry did not name a latest simulator version");
					}
					if (latest != installed || !File.Exists(RunnerPath))
					{
						await InstallSimulatorAsync(latest);
						Installed?.Invoke();
					}
				}
				WriteRunner();
				Status = $"ready (simulator {InstalledVersion}, Node {NodeVersion})";
				return true;
			}
			catch (Exception ex)
			{
				Status = Ready ? $"ready (simulator {InstalledVersion}); last update check failed: {ex.GetBaseException().Message}" : "setup failed: " + ex.GetBaseException().Message;
				Log.Core.Error("battle simulator setup failed", ex);
				return Ready;
			}
			finally
			{
				Busy = false;
				Simulator.Resume();
			}
		}

		private static bool CheckDue()
		{
			try
			{
				if (!File.Exists(LastCheckFile))
				{
					return true;
				}
				var last = DateTime.Parse(File.ReadAllText(LastCheckFile).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
				return (DateTime.UtcNow - last).TotalHours >= 20;
			}
			catch
			{
				return true;
			}
		}

		// ---------------------------------------------------------------- Node

		private static async Task InstallNodeAsync()
		{
			string name = $"node-{NodeVersion}-win-x64";
			string baseUrl = $"https://nodejs.org/dist/{NodeVersion}/";
			Status = "downloading Node.js (about 30 MB, only once)...";
			Log.Core.Info("simulator: downloading " + name);
			string sums = await Http.GetStringAsync(baseUrl + "SHASUMS256.txt");
			string expected = sums.Split('\n').Select(l => l.Trim()).Where(l => l.EndsWith("  " + name + ".zip", StringComparison.Ordinal)).Select(l => l.Split(' ')[0]).FirstOrDefault();
			if (expected == null)
			{
				throw new Exception("Node.js checksum list has no entry for " + name);
			}
			byte[] zip = await Http.GetByteArrayAsync(baseUrl + name + ".zip");
			string actual;
			using (var sha = SHA256.Create())
			{
				actual = string.Concat(sha.ComputeHash(zip).Select(b => b.ToString("x2")));
			}
			if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
			{
				throw new Exception("Node.js download is damaged (checksum mismatch)");
			}
			string dir = Path.GetDirectoryName(NodeExe);
			Directory.CreateDirectory(dir);
			using (var archive = new ZipArchive(new MemoryStream(zip)))
			{
				var entry = archive.GetEntry(name + "/node.exe") ?? throw new Exception("node.exe missing from the Node.js download");
				string tmp = NodeExe + ".tmp";
				entry.ExtractToFile(tmp, true);
				var license = archive.GetEntry(name + "/LICENSE");
				license?.ExtractToFile(Path.Combine(dir, "LICENSE"), true);
				if (File.Exists(NodeExe))
				{
					File.Delete(NodeExe);
				}
				File.Move(tmp, NodeExe);
			}
			File.WriteAllText(Path.Combine(dir, "version.txt"), NodeVersion);
			Log.Core.Info("simulator: Node.js installed");
		}

		// ---------------------------------------------------------------- npm

		private class Pkg
		{
			public string Name;

			public string Version;

			public Dictionary<string, object> Meta;

			public string Dir;
		}

		private static readonly Dictionary<string, Dictionary<string, object>> packuments = new Dictionary<string, Dictionary<string, object>>();

		private static async Task<Dictionary<string, object>> PackumentAsync(string name)
		{
			if (packuments.TryGetValue(name, out var cached))
			{
				return cached;
			}
			var request = new HttpRequestMessage(HttpMethod.Get, Registry + name.Replace("/", "%2f"));
			request.Headers.Accept.ParseAdd("application/vnd.npm.install-v1+json; q=1.0, application/json; q=0.8");
			using var response = await Http.SendAsync(request);
			response.EnsureSuccessStatusCode();
			string json = await response.Content.ReadAsStringAsync();
			var meta = MiniJson.Parse(json) as Dictionary<string, object> ?? throw new Exception("bad registry answer for " + name);
			packuments[name] = meta;
			return meta;
		}

		private static string DistTag(Dictionary<string, object> meta, string tag)
		{
			return meta.TryGetValue("dist-tags", out var t) && t is Dictionary<string, object> tags && tags.TryGetValue(tag, out var v) ? v as string : null;
		}

		private static Dictionary<string, object> Obj(Dictionary<string, object> d, string key)
		{
			return d != null && d.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
		}

		private static async Task InstallSimulatorAsync(string version)
		{
			packuments.Clear();
			string staging = AppDir + ".new";
			if (Directory.Exists(staging))
			{
				Directory.Delete(staging, true);
			}
			Directory.CreateDirectory(staging);
			Status = $"downloading the battle simulator {version}...";
			Log.Core.Info($"simulator: installing {SimPackage} {version}");
			// Where each installed package lives, and what is installed in each node_modules folder.
			var placed = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			var queue = new Queue<Pkg>();
			var rootMeta = await PackumentAsync(SimPackage);
			var root = await PlaceAsync(staging, SimPackage, version, rootMeta, placed);
			queue.Enqueue(root);
			int count = 1;
			while (queue.Count > 0)
			{
				var pkg = queue.Dequeue();
				var versionMeta = Obj(Obj(pkg.Meta, "versions"), pkg.Version);
				foreach (var (dep, range) in Dependencies(versionMeta))
				{
					if (Resolvable(pkg.Dir, staging, dep, range, placed))
					{
						continue;
					}
					var meta = await PackumentAsync(dep);
					string chosen = Semver.MaxSatisfying(Obj(meta, "versions")?.Keys, range) ?? throw new Exception($"no version of {dep} matches {range}");
					// Hoist to the top when the name is free there, else nest under the package that needs it.
					string top = Path.Combine(staging, "node_modules");
					string target = placed.TryGetValue(top, out var atTop) && atTop.ContainsKey(dep) ? Path.Combine(pkg.Dir, "node_modules") : top;
					var child = await PlaceAsync(Path.GetDirectoryName(target), dep, chosen, meta, placed);
					queue.Enqueue(child);
					if (++count > MaxPackages)
					{
						throw new Exception("the simulator needs too many packages, stopped");
					}
				}
			}
			File.WriteAllText(Path.Combine(staging, "package.json"), "{\"name\":\"rolcsys-tavern-sim\",\"private\":true}");
			File.WriteAllText(Path.Combine(staging, "installed.txt"), version);
			// Swap folders: the running simulator must be stopped by the caller's Installed handler first,
			// so retry the swap for a few seconds.
			Simulator.StopForUpdate();
			string old = AppDir + ".old";
			for (int attempt = 0; ; attempt++)
			{
				try
				{
					if (Directory.Exists(old))
					{
						Directory.Delete(old, true);
					}
					if (Directory.Exists(AppDir))
					{
						Directory.Move(AppDir, old);
					}
					Directory.Move(staging, AppDir);
					break;
				}
				catch when (attempt < 10)
				{
					await Task.Delay(500);
				}
			}
			try
			{
				Directory.Delete(old, true);
			}
			catch
			{
			}
			Log.Core.Info($"simulator: installed {version} ({count} packages)");
		}

		private static IEnumerable<(string, string)> Dependencies(Dictionary<string, object> versionMeta)
		{
			var deps = Obj(versionMeta, "dependencies");
			if (deps != null)
			{
				foreach (var kv in deps)
				{
					yield return (kv.Key, kv.Value as string ?? "*");
				}
			}
			// npm 7+ installs required peers too.
			var peers = Obj(versionMeta, "peerDependencies");
			var peerMeta = Obj(versionMeta, "peerDependenciesMeta");
			if (peers != null)
			{
				foreach (var kv in peers)
				{
					bool optional = Obj(peerMeta, kv.Key) is Dictionary<string, object> pm && pm.TryGetValue("optional", out var o) && o is bool b && b;
					if (!optional && (deps == null || !deps.ContainsKey(kv.Key)))
					{
						yield return (kv.Key, kv.Value as string ?? "*");
					}
				}
			}
		}

		/// <summary>Node's lookup: the package's own node_modules, then each parent's, up to the top.</summary>
		private static bool Resolvable(string fromDir, string top, string name, string range, Dictionary<string, Dictionary<string, string>> placed)
		{
			string dir = fromDir;
			while (dir != null && dir.Length >= top.Length)
			{
				string nm = Path.GetFileName(dir) == "node_modules" ? dir : Path.Combine(dir, "node_modules");
				if (placed.TryGetValue(nm, out var there) && there.TryGetValue(name, out string v))
				{
					return Semver.Satisfies(v, range);
				}
				dir = Path.GetDirectoryName(dir);
			}
			return false;
		}

		private static async Task<Pkg> PlaceAsync(string parentDir, string name, string version, Dictionary<string, object> meta, Dictionary<string, Dictionary<string, string>> placed)
		{
			var versionMeta = Obj(Obj(meta, "versions"), version) ?? throw new Exception($"{name} {version} is not in the registry");
			var dist = Obj(versionMeta, "dist") ?? throw new Exception($"{name} {version} has no download");
			string tarball = dist.TryGetValue("tarball", out var t) ? t as string : null;
			string integrity = dist.TryGetValue("integrity", out var i) ? i as string : null;
			string shasum = dist.TryGetValue("shasum", out var s) ? s as string : null;
			if (tarball == null || !tarball.StartsWith(Registry, StringComparison.OrdinalIgnoreCase))
			{
				throw new Exception($"{name} {version} downloads from an unexpected place");
			}
			byte[] data = await Http.GetByteArrayAsync(tarball);
			Verify(name, data, integrity, shasum);
			string nm = Path.Combine(parentDir, "node_modules");
			string dir = Path.Combine(nm, name.Replace('/', Path.DirectorySeparatorChar));
			Tar.ExtractTgz(data, dir);
			if (!placed.TryGetValue(nm, out var there))
			{
				placed[nm] = there = new Dictionary<string, string>();
			}
			there[name] = version;
			return new Pkg { Name = name, Version = version, Meta = meta, Dir = dir };
		}

		private static void Verify(string name, byte[] data, string integrity, string shasum)
		{
			if (!string.IsNullOrEmpty(integrity) && integrity.StartsWith("sha512-", StringComparison.Ordinal))
			{
				using var sha = SHA512.Create();
				if (Convert.ToBase64String(sha.ComputeHash(data)) != integrity.Substring(7))
				{
					throw new Exception(name + " download is damaged (integrity mismatch)");
				}
				return;
			}
			if (!string.IsNullOrEmpty(shasum))
			{
				using var sha1 = SHA1.Create();
				if (!string.Equals(string.Concat(sha1.ComputeHash(data).Select(b => b.ToString("x2"))), shasum, StringComparison.OrdinalIgnoreCase))
				{
					throw new Exception(name + " download is damaged (checksum mismatch)");
				}
				return;
			}
			throw new Exception(name + " has no checksum to verify");
		}

		private static void WriteRunner()
		{
			if (!Directory.Exists(AppDir))
			{
				return;
			}
			string text = SimRunnerScript.Text;
			if (!File.Exists(RunnerPath) || File.ReadAllText(RunnerPath) != text)
			{
				File.WriteAllText(RunnerPath, text, new UTF8Encoding(false));
			}
		}
	}

	/// <summary>Minimal reader for npm's .tgz packages (ustar, pax and GNU long names).</summary>
	internal static class Tar
	{
		public static void ExtractTgz(byte[] tgz, string targetDir)
		{
			byte[] tar;
			using (var gz = new GZipStream(new MemoryStream(tgz), CompressionMode.Decompress))
			using (var ms = new MemoryStream())
			{
				gz.CopyTo(ms);
				tar = ms.ToArray();
			}
			string fullTarget = Path.GetFullPath(targetDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			Directory.CreateDirectory(fullTarget);
			int pos = 0;
			string longName = null;
			while (pos + 512 <= tar.Length)
			{
				if (tar.Skip(pos).Take(512).All(b => b == 0))
				{
					break;
				}
				string name = Str(tar, pos, 100);
				long size = Octal(tar, pos + 124, 12);
				char type = (char)tar[pos + 156];
				string prefix = Str(tar, pos + 345, 155);
				int dataStart = pos + 512;
				pos = dataStart + (int)((size + 511) / 512 * 512);
				if (type == 'x' || type == 'L')
				{
					string body = Encoding.UTF8.GetString(tar, dataStart, (int)size);
					if (type == 'L')
					{
						longName = body.TrimEnd('\0');
					}
					else
					{
						foreach (string rec in body.Split('\n'))
						{
							int eq = rec.IndexOf(" path=", StringComparison.Ordinal);
							if (eq > 0)
							{
								longName = rec.Substring(eq + 6);
							}
						}
					}
					continue;
				}
				if (type == 'g')
				{
					continue;
				}
				string path = longName ?? (prefix.Length > 0 ? prefix + "/" + name : name);
				longName = null;
				if (type != '0' && type != '\0' && type != '7')
				{
					continue;
				}
				// npm packs everything under one top folder (usually "package/"): drop it.
				int slash = path.IndexOf('/');
				if (slash < 0)
				{
					continue;
				}
				string relative = path.Substring(slash + 1).Replace('/', Path.DirectorySeparatorChar);
				string full = Path.GetFullPath(Path.Combine(fullTarget, relative));
				if (!full.StartsWith(fullTarget, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(full));
				using var f = File.Create(full);
				f.Write(tar, dataStart, (int)size);
			}
		}

		private static string Str(byte[] b, int start, int len)
		{
			int end = start;
			while (end < start + len && b[end] != 0)
			{
				end++;
			}
			return Encoding.UTF8.GetString(b, start, end - start);
		}

		private static long Octal(byte[] b, int start, int len)
		{
			string s = Str(b, start, len).Trim(' ', '\0');
			long v = 0;
			foreach (char c in s)
			{
				if (c < '0' || c > '7')
				{
					break;
				}
				v = v * 8 + (c - '0');
			}
			return v;
		}
	}

	/// <summary>Just enough of npm's version ranges (^ ~ x * >= < = || and a - b) to pick dependency versions.</summary>
	internal static class Semver
	{
		private struct V : IComparable<V>
		{
			public int Major, Minor, Patch;

			public string Pre;

			public int CompareTo(V o)
			{
				int c = Major.CompareTo(o.Major);
				if (c == 0)
				{
					c = Minor.CompareTo(o.Minor);
				}
				if (c == 0)
				{
					c = Patch.CompareTo(o.Patch);
				}
				if (c == 0)
				{
					c = Pre == null ? (o.Pre == null ? 0 : 1) : o.Pre == null ? -1 : string.CompareOrdinal(Pre, o.Pre);
				}
				return c;
			}
		}

		private static bool TryParse(string s, out V v)
		{
			v = default;
			s = s.Trim().TrimStart('v', '=');
			int plus = s.IndexOf('+');
			if (plus >= 0)
			{
				s = s.Substring(0, plus);
			}
			int dash = s.IndexOf('-');
			if (dash >= 0)
			{
				v.Pre = s.Substring(dash + 1);
				s = s.Substring(0, dash);
			}
			string[] p = s.Split('.');
			return p.Length == 3 && int.TryParse(p[0], out v.Major) && int.TryParse(p[1], out v.Minor) && int.TryParse(p[2], out v.Patch);
		}

		public static string MaxSatisfying(IEnumerable<string> versions, string range)
		{
			if (versions == null)
			{
				return null;
			}
			string best = null;
			V bestV = default;
			foreach (string s in versions)
			{
				if (TryParse(s, out V v) && Satisfies(s, range) && (best == null || v.CompareTo(bestV) > 0))
				{
					best = s;
					bestV = v;
				}
			}
			return best;
		}

		public static bool Satisfies(string version, string range)
		{
			if (!TryParse(version, out V v))
			{
				return false;
			}
			range = (range ?? "").Trim();
			if (range.StartsWith("npm:", StringComparison.Ordinal) || range.Contains("://") || range.Contains("/"))
			{
				return false;
			}
			foreach (string alt in range.Split(new[] { "||" }, StringSplitOptions.None))
			{
				if (SatisfiesAll(v, alt.Trim()))
				{
					return true;
				}
			}
			return false;
		}

		private static bool SatisfiesAll(V v, string set)
		{
			if (set == "" || set == "*" || set == "x" || set == "latest")
			{
				return v.Pre == null;
			}
			var hyphen = set.Split(new[] { " - " }, StringSplitOptions.None);
			if (hyphen.Length == 2)
			{
				return Compare(v, ">=", hyphen[0]) && Compare(v, "<=", hyphen[1]);
			}
			// Prereleases only match when a comparator names the same major.minor.patch with a prerelease.
			bool preAllowed = v.Pre == null;
			foreach (string raw in set.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string c = raw;
				string op = "";
				foreach (string o in new[] { ">=", "<=", ">", "<", "=", "^", "~" })
				{
					if (c.StartsWith(o, StringComparison.Ordinal))
					{
						op = o;
						c = c.Substring(o.Length).Trim();
						break;
					}
				}
				if (v.Pre != null && TryParse(c, out V cv) && cv.Pre != null && cv.Major == v.Major && cv.Minor == v.Minor && cv.Patch == v.Patch)
				{
					preAllowed = true;
				}
				if (!Compare(v, op, c))
				{
					return false;
				}
			}
			return preAllowed;
		}

		/// <summary>Compares against one comparator; partial versions like 1, 1.2, 1.x act as ranges.</summary>
		private static bool Compare(V v, string op, string text)
		{
			text = text.Trim().TrimStart('v', '=');
			string[] parts = text.Split('-')[0].Split('.');
			int given = 0;
			var lo = new V();
			int[] nums = new int[3];
			for (int i = 0; i < 3; i++)
			{
				if (i < parts.Length && int.TryParse(parts[i], out int n))
				{
					nums[i] = n;
					given++;
				}
				else
				{
					break;
				}
			}
			lo.Major = nums[0];
			lo.Minor = nums[1];
			lo.Patch = nums[2];
			if (given == 3 && text.Contains("-"))
			{
				lo.Pre = text.Substring(text.IndexOf('-') + 1);
			}
			if (given == 0)
			{
				return true;
			}
			// Exclusive upper bound for a partial version / caret / tilde.
			V Upper(int level)
			{
				var u = new V { Major = lo.Major, Minor = lo.Minor, Patch = 0, Pre = "0" };
				if (level == 0)
				{
					u.Major++;
					u.Minor = 0;
				}
				else
				{
					u.Minor++;
				}
				return u;
			}
			bool Ge(V a) => v.CompareTo(a) >= 0;
			bool Lt(V a) => v.CompareTo(a) < 0;
			switch (op)
			{
				case "^":
					{
						int level = lo.Major > 0 || given == 1 ? 0 : lo.Minor > 0 || given == 2 ? 1 : 2;
						if (level == 2)
						{
							var u = new V { Major = 0, Minor = 0, Patch = lo.Patch + 1, Pre = "0" };
							return Ge(lo) && Lt(u);
						}
						return Ge(lo) && Lt(Upper(level));
					}
				case "~":
					return Ge(lo) && Lt(Upper(given == 1 ? 0 : 1));
				case ">=":
					return Ge(lo);
				case ">":
					return given == 3 ? v.CompareTo(lo) > 0 : !Lt(Upper(given == 1 ? 0 : 1));
				case "<=":
					return given == 3 ? v.CompareTo(lo) <= 0 : Lt(Upper(given == 1 ? 0 : 1));
				case "<":
					return Lt(lo);
				default:
					return given == 3 ? v.CompareTo(lo) == 0 : Ge(lo) && Lt(Upper(given == 1 ? 0 : 1));
			}
		}
	}
}
