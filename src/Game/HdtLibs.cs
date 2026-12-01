using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BGCompanion;
using HearthDb.Enums;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Hearthstone Deck Tracker still installs two libraries that read Hearthstone's memory (HearthMirror and
	/// untapped-scry-dotnet). They are only used when HDT is installed on this PC. Without them the app still runs,
	/// but lobby MMRs, your BattleTag, the Solo/Duos menu choice, the lobby's tribes and the partner's Dark Gift
	/// screen are not available. We call them by name so the app builds without them.
	/// </summary>
	public static class HdtLibs
	{
		private static bool initialized;

		private static System.Type reflectionType;

		private static bool loggedMethods;

		public static string Folder { get; private set; }

		public static string Version { get; private set; }

		public static bool MirrorAvailable => MirrorClient() != null;

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool SetDllDirectory(string path);

		public static void Init()
		{
			if (initialized)
			{
				return;
			}
			initialized = true;
			Folder = FindFolder();
			if (Folder == null)
			{
				Log.Core.Warn("Hearthstone Deck Tracker is not installed: lobby MMRs, BattleTag and tribes from memory are off");
				return;
			}
			Version = Path.GetFileName(Folder);
			Log.Core.Info("using Hearthstone Deck Tracker's memory reader from " + Folder);
			try
			{
				SetDllDirectory(Folder);
			}
			catch
			{
			}
			AppDomain.CurrentDomain.AssemblyResolve += Resolve;
		}

		private static string FindFolder()
		{
			var candidates = new List<string>();
			string custom = BGCompanion.Settings.Instance?.hdtFolder;
			if (!string.IsNullOrWhiteSpace(custom))
			{
				candidates.Add(custom);
			}
			string squirrel = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HearthstoneDeckTracker");
			if (Directory.Exists(squirrel))
			{
				candidates.AddRange(Directory.GetDirectories(squirrel, "app-*")
					.OrderByDescending(d => System.Version.TryParse(Path.GetFileName(d).Substring(4), out var v) ? v : new Version(0, 0)));
				candidates.Add(squirrel);
			}
			return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "HearthMirror.dll")) || File.Exists(Path.Combine(d, "HearthstoneDeckTracker.exe")));
		}

		private static Assembly Resolve(object sender, ResolveEventArgs args)
		{
			string name = new AssemblyName(args.Name).Name;
			if (Folder == null)
			{
				return null;
			}
			foreach (string ext in new[] { ".dll", ".exe" })
			{
				string path = Path.Combine(Folder, name + ext);
				if (File.Exists(path))
				{
					try
					{
						return Assembly.LoadFrom(path);
					}
					catch (Exception ex)
					{
						Log.Core.Warn($"could not load {name} from HDT: {ex.Message}");
					}
				}
			}
			return null;
		}

		private static Assembly Load(string name)
		{
			Init();
			var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
			if (loaded != null)
			{
				return loaded;
			}
			if (Folder == null)
			{
				return null;
			}
			string path = Path.Combine(Folder, name + ".dll");
			return File.Exists(path) ? Assembly.LoadFrom(path) : null;
		}

		/// <summary>HearthMirror's client object (HearthMirror.Reflection.Client), or null.</summary>
		public static object MirrorClient()
		{
			try
			{
				if (reflectionType == null)
				{
					reflectionType = Load("HearthMirror")?.GetType("HearthMirror.Reflection");
				}
				if (reflectionType == null)
				{
					return null;
				}
				object client = reflectionType.GetProperty("Client", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null)
					?? reflectionType.GetField("Client", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
				if (client != null && !loggedMethods)
				{
					loggedMethods = true;
					var names = client.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
						.Where(m => m.Name.Contains("Bacon") || m.Name.Contains("Battlegrounds") || m.Name.Contains("Race") || m.Name.Contains("BattleTag"))
						.Select(m => m.Name).Distinct().OrderBy(n => n);
					Log.Core.Info("HearthMirror methods: " + string.Join(", ", names));
				}
				return client;
			}
			catch (Exception ex)
			{
				Log.Core.Warn("HearthMirror could not be loaded: " + ex.GetBaseException().Message);
				reflectionType = typeof(void);
				return null;
			}
		}

		public static object Call(string method)
		{
			object client = MirrorClient();
			if (client == null)
			{
				return null;
			}
			var m = client.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == 0);
			return m?.Invoke(client, null);
		}

		private static object Get(object o, string member)
		{
			if (o == null)
			{
				return null;
			}
			var t = o.GetType();
			return t.GetProperty(member)?.GetValue(o) ?? t.GetField(member)?.GetValue(o);
		}

		/// <summary>"Name#1234" of the logged-in player, or null.</summary>
		public static string BattleTag()
		{
			try
			{
				object tag = Call("GetBattleTag");
				string name = Get(tag, "Name") as string;
				object number = Get(tag, "Number");
				return name == null ? null : (number != null ? name + "#" + number : name);
			}
			catch
			{
				return null;
			}
		}

		public static string BattleTagName()
		{
			string tag = BattleTag();
			return tag?.Split('#')[0];
		}

		/// <summary>"SOLO" or "DUOS" as picked in the Battlegrounds menu, or null.</summary>
		public static string SelectedBattlegroundsMode()
		{
			return Call("GetSelectedBattlegroundsGameMode")?.ToString();
		}

		/// <summary>(solo rating, duos rating) from the client, zeros when unknown.</summary>
		public static (int Solo, int Duos) Rating()
		{
			try
			{
				object info = Call("GetBaconRatingInfo");
				int solo = Get(info, "Rating") is int r ? r : 0;
				int duos = Get(info, "DuosRating") is int d ? d : 0;
				return (solo, duos);
			}
			catch (Exception ex)
			{
				Log.Core.Debug("rating not readable: " + ex.GetBaseException().Message);
				return (0, 0);
			}
		}

		/// <summary>The tribes in the current lobby.</summary>
		public static HashSet<Race> AvailableRaces()
		{
			var result = new HashSet<Race>();
			try
			{
				object races = Call("GetAvailableBattlegroundsRaces") ?? Call("GetAvailableBattlegroundRaces");
				if (Get(races, "Races") is IEnumerable inner)
				{
					races = inner;
				}
				if (races is IEnumerable list)
				{
					foreach (object r in list)
					{
						if (r is int i)
						{
							result.Add((Race)i);
						}
						else if (r != null && Enum.TryParse(r.ToString(), out Race race))
						{
							result.Add(race);
						}
						else if (r != null && r.GetType().IsEnum)
						{
							result.Add((Race)Convert.ToInt32(r));
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Core.Debug("lobby tribes not readable: " + ex.GetBaseException().Message);
			}
			return result;
		}
	}
}
