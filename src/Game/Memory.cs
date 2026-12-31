using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Text;
using BGCompanion;
using HackF5.UnitySpy;
using HackF5.UnitySpy.Detail;
using HackF5.UnitySpy.Offsets;
using HackF5.UnitySpy.ProcessFacade;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Reads Hearthstone's memory with UnitySpy (MIT, see licenses/UnitySpy-LICENSE.txt): the game's own objects,
	/// read-only, never changed. Used for what the log files do not have: the lobby's tribes and players,
	/// your rating, the Solo/Duos choice in the menu, the partner's Dark Gift screen.
	/// </summary>
	public static class Memory
	{
		// (volatile: set by the background connect, read by the UI thread)
		private static volatile IAssemblyImage image;

		private static volatile int imagePid;

		private static DateTime lastFailure = DateTime.MinValue;

		private static string lastError;

		public static string Status { get; private set; } = "not connected yet";

		/// <summary>Assembly-CSharp of the running Hearthstone, wrapped for path-style access, or null.</summary>
		public static dynamic Root
		{
			get
			{
				var img = Image();
				return img == null ? null : new MemNode(img);
			}
		}

		public static IAssemblyImage Image()
		{
			try
			{
				var process = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
				if (process == null)
				{
					image = null;
					Status = "Hearthstone is not running";
					return null;
				}
				if (image != null && imagePid == process.Id)
				{
					return image;
				}
				if ((DateTime.Now - lastFailure).TotalSeconds < 10.0)
				{
					return null;
				}
				// Connecting takes seconds (it maps the game's Mono image). It used to run on the first caller, the UI
				// thread, and froze every overlay for ~6 s after a start: now it runs in the background and callers
				// get null (= "not yet") until it is done, as when the game is not running.
				if (connecting == null || connecting.IsCompleted)
				{
					connecting = System.Threading.Tasks.Task.Run(() => Connect(process));
				}
				return null;
			}
			catch (Exception ex)
			{
				Failed(ex);
				return null;
			}
		}

		private static volatile System.Threading.Tasks.Task connecting;

		private static void Connect(Process process)
		{
			try
			{
				string exe = process.MainModule.FileName;
				var offsets = MonoLibraryOffsets.GetOffsets(exe, force: true);
				var facade = new UnityProcessFacade(new ProcessFacadeWindows(process), offsets);
				var created = AssemblyImageFactory.Create(facade, "Assembly-CSharp");
				facadeForOthers = facade;
				imagePid = process.Id;
				image = created;
				Status = "connected";
				Log.Core.Info("memory: connected to Hearthstone (" + FileVersionInfo.GetVersionInfo(Path.Combine(Path.GetDirectoryName(exe), "UnityPlayer.dll")).FileVersion + ")");
			}
			catch (Exception ex)
			{
				Failed(ex);
			}
		}

		private static void Failed(Exception ex)
		{
			image = null;
			lastFailure = DateTime.Now;
			string msg = ex.GetBaseException().Message;
			Status = "could not read the game: " + msg;
			if (msg != lastError)
			{
				lastError = msg;
				Log.Core.Warn("memory: " + Status);
			}
		}

		private static volatile UnityProcessFacade facadeForOthers;

		private static UnityProcessFacade dumpFacade;

		/// <summary>When the dump has to stop (some game structures make reading crawl).</summary>
		private static DateTime dumpDeadline;

		private static bool OutOfTime => DateTime.Now > dumpDeadline;

		private static IAssemblyImage OpenFresh()
		{
			var process = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
			if (process == null)
			{
				return null;
			}
			string exe = process.MainModule.FileName;
			var offsets = MonoLibraryOffsets.GetOffsets(exe, force: true);
			dumpFacade = new UnityProcessFacade(new ProcessFacadeWindows(process), offsets);
			return AssemblyImageFactory.Create(dumpFacade, "Assembly-CSharp");
		}

		private static object GetFrom(IAssemblyImage img, string path)
		{
			try
			{
				dynamic node = new MemNode(img);
				foreach (string part in path.Split('.'))
				{
					if (node == null)
					{
						return null;
					}
					node = node[part];
				}
				return node is MemNode n ? n.Value : (object)node;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>Writes what the dump has so far, so a dump that gets stuck still leaves something to look at.</summary>
		private static void Flush(StringBuilder sb, string path)
		{
			try
			{
				File.WriteAllText(path, sb.ToString() + (OutOfTime ? "" : "\r\n(dump still running...)\r\n"));
			}
			catch
			{
			}
		}

		/// <summary>Another of the game's assemblies (for example the one with the service registry).</summary>
		private static IAssemblyImage OtherImage(string name)
		{
			try
			{
				var f = dumpFacade ?? facadeForOthers;
				return f == null ? null : AssemblyImageFactory.Create(f, name);
			}
			catch
			{
				return null;
			}
		}

		public static void Reset()
		{
			image = null;
		}

		/// <summary>Follows a path like "GameState.s_instance.m_gameEntity" and returns the raw value (or null).</summary>
		public static object Get(string path)
		{
			try
			{
				dynamic node = Root;
				foreach (string part in path.Split('.'))
				{
					if (node == null)
					{
						return null;
					}
					node = node[part];
				}
				return node is MemNode n ? n.Value : (object)node;
			}
			catch
			{
				return null;
			}
		}

		// ---------- what the app reads ----------

		/// <summary>
		/// The mode picked on the Battlegrounds screen: "SOLO", "DUOS", or null when not on that screen.
		/// The screen's stats frame carries the game type: 23 on Solo, 37 on Duos (checked against memory dumps
		/// of both screens).
		/// </summary>
		public static string SelectedMode()
		{
			object type = Get("BaconDisplay.m_instance.m_statFrameDataModel.m_GameType");
			switch (ToInt(type))
			{
				case 23:
					return "SOLO";
				case 37:
					return "DUOS";
				default:
					return null;
			}
		}

		/// <summary>
		/// The lobby's tribes, as card-data names (BEAST, MECHANICAL...), or null when not readable.
		/// Hearthstone keeps them on the GameState; the field name is found by searching its fields.
		/// </summary>
		public static List<string> AvailableRaces()
		{
			var game = Get("GameState.s_instance") as IManagedObjectInstance;
			if (game == null)
			{
				return null;
			}
			foreach (var field in game.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic && f.Name.IndexOf("Race", StringComparison.OrdinalIgnoreCase) >= 0
				&& f.Name.IndexOf("Banned", StringComparison.OrdinalIgnoreCase) < 0 && f.Name.IndexOf("Teammate", StringComparison.OrdinalIgnoreCase) < 0))
			{
				try
				{
					object value = game.GetValue<object>(field.Name);
					var races = Numbers(value).Select(n => RaceName(n)).Where(r => r != null).Distinct().ToList();
					if (races.Count >= 3 && races.Count <= 10)
					{
						if (racesField != field.Name)
						{
							racesField = field.Name;
							Log.Tribes.Info($"memory: lobby tribes from GameState.{field.Name}: {string.Join(", ", races)}");
						}
						return races;
					}
				}
				catch
				{
				}
			}
			return null;
		}

		private static string racesField;

		/// <summary>The player's (solo, duos) rating from Hearthstone's net cache, zeros when unknown.</summary>
		public static (int Solo, int Duos) Rating()
		{
			try
			{
				var info = NetCacheEntry("NetCacheBaconRatingInfo") as IManagedObjectInstance;
				if (info == null)
				{
					return (0, 0);
				}
				// Field names differ between game builds: take the int fields with "Rating" in the name, the one
				// mentioning Duo(s) is the Duos rating.
				int solo = 0;
				int duos = 0;
				foreach (var f in info.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic && f.Name.IndexOf("Rating", StringComparison.OrdinalIgnoreCase) >= 0))
				{
					object v;
					try
					{
						v = info.GetValue<object>(f.Name);
					}
					catch
					{
						continue;
					}
					if (!(v is int) && !(v is long) && !(v is short))
					{
						continue;
					}
					bool isDuo = f.Name.IndexOf("Duo", StringComparison.OrdinalIgnoreCase) >= 0;
					bool other = f.Name.IndexOf("Mercenar", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("Prev", StringComparison.OrdinalIgnoreCase) >= 0;
					if (other)
					{
						continue;
					}
					if (isDuo && duos == 0)
					{
						duos = ToInt(v);
					}
					else if (!isDuo && solo == 0)
					{
						solo = ToInt(v);
					}
				}
				if (!ratingFieldsLogged)
				{
					ratingFieldsLogged = true;
					Log.Core.Info("memory: rating fields " + string.Join(", ", info.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic).Select(f => f.Name)) + $" -> solo {solo}, duos {duos}");
				}
				return (solo, duos);
			}
			catch
			{
				return (0, 0);
			}
		}

		private static bool ratingFieldsLogged;

		private static IAssemblyImage servicesImage;

		private static int servicesImagePid;

		private static IManagedObjectInstance netCache;

		private static DateTime netCacheLookup = DateTime.MinValue;

		/// <summary>
		/// The game's NetCache (account data: ratings...). Older builds had NetCache.s_instance; now it is one of the
		/// services in Blizzard.T5.Services.ServiceManager.s_runtimeServices (in the Blizzard.T5.ServiceLocator
		/// assembly, found with a memory dump).
		/// </summary>
		private static IManagedObjectInstance NetCacheInstance()
		{
			if (Get("NetCache.s_instance") is IManagedObjectInstance old)
			{
				return old;
			}
			if (netCache != null && imagePid == servicesImagePid && (DateTime.Now - netCacheLookup).TotalMinutes < 5)
			{
				return netCache;
			}
			if ((DateTime.Now - netCacheLookup).TotalSeconds < 10)
			{
				return netCache;
			}
			netCacheLookup = DateTime.Now;
			netCache = null;
			try
			{
				if (Image() == null || facadeForOthers == null)
				{
					return null;
				}
				if (servicesImage == null || servicesImagePid != imagePid)
				{
					servicesImage = AssemblyImageFactory.Create(facadeForOthers, "Blizzard.T5.ServiceLocator");
					servicesImagePid = imagePid;
				}
				var manager = servicesImage.TypeDefinitions.FirstOrDefault(t => t.FullName == "Blizzard.T5.Services.ServiceManager");
				var locator = manager?.GetStaticValue<object>("s_runtimeServices") as IManagedObjectInstance;
				var services = locator?.GetValue<object>("m_services") as IManagedObjectInstance;
				var entries = services?.GetValue<object>("_entries") as object[];
				if (entries == null)
				{
					return null;
				}
				foreach (var entry in entries.OfType<IManagedObjectInstance>())
				{
					object info;
					try
					{
						info = entry.GetValue<object>("value");
					}
					catch
					{
						continue;
					}
					var found = FindByClass(info as IManagedObjectInstance, "NetCache", 2);
					if (found != null)
					{
						netCache = found;
						Log.Core.Info("memory: found NetCache in the game's services");
						break;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Core.Debug("memory: NetCache lookup failed: " + ex.Message);
			}
			return netCache;
		}

		/// <summary>The object itself or one of its fields (a few levels down) whose class has this name.</summary>
		private static IManagedObjectInstance FindByClass(IManagedObjectInstance o, string className, int depth)
		{
			if (o == null)
			{
				return null;
			}
			if (o.TypeDefinition.Name == className)
			{
				return o;
			}
			if (depth <= 0)
			{
				return null;
			}
			foreach (var f in o.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic))
			{
				try
				{
					if (o.GetValue<object>(f.Name) is IManagedObjectInstance child)
					{
						var hit = FindByClass(child, className, depth - 1);
						if (hit != null)
						{
							return hit;
						}
					}
				}
				catch
				{
				}
			}
			return null;
		}

		private static bool cacheShapeLogged;

		/// <summary>NetCache objects found recently (the values are read live from them each time).</summary>
		private static readonly Dictionary<string, (IManagedObjectInstance Obj, DateTime When)> entryCache = new Dictionary<string, (IManagedObjectInstance, DateTime)>();

		/// <summary>Finds an object of the given class among NetCache's cached data (whatever collection holds it).</summary>
		private static object NetCacheEntry(string className)
		{
			var nc = NetCacheInstance();
			IManagedObjectInstance cache = null;
			try
			{
				cache = nc?.GetValue<object>("m_netCache") as IManagedObjectInstance;
			}
			catch
			{
			}
			if (cache == null)
			{
				return null;
			}
			if (entryCache.TryGetValue(className, out var known) && (DateTime.Now - known.When).TotalSeconds < 30)
			{
				return known.Obj;
			}
			var hit = Search(cache, className, 5);
			entryCache[className] = (hit, DateTime.Now);
			if (hit == null && !cacheShapeLogged)
			{
				cacheShapeLogged = true;
				Log.Core.Info($"memory: {className} not found in NetCache ({cache.TypeDefinition.FullName}: " + string.Join(", ", cache.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic).Select(f => f.Name)) + ")");
			}
			return hit;
		}

		/// <summary>Looks through objects, their fields, arrays and dictionary entries for an object of a class.</summary>
		private static IManagedObjectInstance Search(object node, string className, int depth)
		{
			switch (node)
			{
				case IManagedObjectInstance o:
					if (o.TypeDefinition.Name == className)
					{
						return o;
					}
					if (depth <= 0)
					{
						return null;
					}
					foreach (var f in o.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic))
					{
						object v;
						try
						{
							v = o.GetValue<object>(f.Name);
						}
						catch
						{
							continue;
						}
						var hit = Search(v, className, depth - 1);
						if (hit != null)
						{
							return hit;
						}
					}
					return null;
				case object[] items when depth > 0:
					foreach (object item in items.Take(500))
					{
						var hit = Search(item, className, depth - 1);
						if (hit != null)
						{
							return hit;
						}
					}
					return null;
				default:
					return null;
			}
		}

		/// <summary>"Name#1234" of the logged-in player, or null.</summary>
		public static string BattleTag()
		{
			try
			{
				dynamic tag = Root?["BnetPresenceMgr"]?["s_instance"]?["m_myPlayer"]?["m_account"]?["m_battleTag"];
				if (tag == null)
				{
					return null;
				}
				string name = tag["m_name"];
				object number = tag["m_number"];
				return name == null ? null : (number != null ? name + "#" + number : name);
			}
			catch
			{
				return null;
			}
		}

		private static int IntField(IManagedObjectInstance o, params string[] names)
		{
			foreach (string n in names)
			{
				try
				{
					return Convert.ToInt32(o.GetValue<object>(n));
				}
				catch
				{
				}
			}
			return 0;
		}

		private static IEnumerable<int> Numbers(object value)
		{
			if (value is IManagedObjectInstance list)
			{
				// List<T>: _items / _size
				object items = null;
				int size = -1;
				try
				{
					items = list.GetValue<object>("_items");
					size = Convert.ToInt32(list.GetValue<object>("_size"));
				}
				catch
				{
				}
				value = items;
				if (value is Array a && size >= 0)
				{
					return a.Cast<object>().Take(size).Select(ToInt).Where(n => n > 0).ToList();
				}
			}
			if (value is Array array)
			{
				return array.Cast<object>().Select(ToInt).Where(n => n > 0).ToList();
			}
			return Enumerable.Empty<int>();
		}

		private static int ToInt(object o)
		{
			try
			{
				return o == null ? 0 : Convert.ToInt32(o);
			}
			catch
			{
				return 0;
			}
		}

		private static string RaceName(int race)
		{
			if (!Enum.IsDefined(typeof(HearthDb.Enums.Race), race))
			{
				return null;
			}
			string name = ((HearthDb.Enums.Race)race).ToString();
			return name switch
			{
				"PET" => "BEAST",
				"MECHANICAL" => "MECHANICAL",
				"INVALID" => null,
				"ALL" => null,
				_ => name
			};
		}

		// ---------- diagnostics ----------

		/// <summary>
		/// Writes what the reader can see to MemoryDump.txt in the app's data folder: the Battlegrounds-related
		/// classes and the fields of the main game objects. Used to find where Hearthstone keeps things.
		/// </summary>
		private static DateTime guideReadAt;

		private static bool guideOpen;

		private static string guideFields;

		/// <summary>
		/// Whether the Battlegrounds Guide (the journal: tavern spells, tiers, types) is open. Read at most ~3 times
		/// a second from the guide button's state; its yes/no fields are logged when they change, to check which one it is.
		/// </summary>
		public static bool GuideOpen()
		{
			if ((DateTime.Now - guideReadAt).TotalMilliseconds < 300)
			{
				return guideOpen;
			}
			guideReadAt = DateTime.Now;
			try
			{
				var o = Get("BattlegroundsGuideButton.s_instance") as IManagedObjectInstance;
				if (o == null)
				{
					return guideOpen = false;
				}
				bool open = false;
				var seen = new List<string>();
				foreach (var f in o.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic))
				{
					object v;
					try
					{
						v = o.GetValue<object>(f.Name);
					}
					catch
					{
						continue;
					}
					if (v is bool b)
					{
						seen.Add(f.Name + "=" + (b ? 1 : 0));
						if (b && System.Text.RegularExpressions.Regex.IsMatch(f.Name, "open|shown|showing|visible|displayed|active", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
							&& f.Name.IndexOf("tutorial", StringComparison.OrdinalIgnoreCase) < 0)
						{
							open = true;
						}
					}
				}
				string fields = string.Join(", ", seen);
				if (fields != guideFields)
				{
					guideFields = fields;
					BGCompanion.Log.Core.Debug("memory: guide button " + fields + (open ? " -> guide open" : ""));
				}
				return guideOpen = open;
			}
			catch
			{
				return guideOpen = false;
			}
		}

		private static DateTime friendsReadAt;

		private static bool friendsOpen;

		/// <summary>
		/// Whether the game's friends list is open (read at most ~3 times a second). The game creates its frame when it
		/// opens and clears the field on every way of closing it.
		/// </summary>
		public static bool FriendsListOpen()
		{
			if ((DateTime.Now - friendsReadAt).TotalMilliseconds >= 300)
			{
				friendsReadAt = DateTime.Now;
				bool open = Get("ChatMgr.s_instance.m_friendListFrame") != null;
				if (open != friendsOpen)
				{
					friendsOpen = open;
					BGCompanion.Log.Core.Info("friends list " + (open ? "open: left panels hidden" : "closed"));
				}
			}
			return friendsOpen;
		}

		public static string Dump()
		{
			var sb = new StringBuilder();
			string path = Path.Combine(Settings.Folder, "MemoryDump.txt");
			dumpDeadline = DateTime.Now.AddSeconds(60);
			Directory.CreateDirectory(Settings.Folder);
			try
			{
				// Its own fresh view of the game (classes loaded since the last read would otherwise be read from
				// stale addresses), separate from the one the overlays use, so the app keeps running meanwhile.
				var img = OpenFresh();
				sb.AppendLine($"Bob's Grotto memory dump {DateTime.Now:yyyy-MM-dd HH:mm:ss}, status: {Status}");
				if (img != null)
				{
					var types = img.TypeDefinitions.ToList();
					sb.AppendLine($"{types.Count} classes");
					sb.AppendLine();
					sb.AppendLine("== classes with Bacon / Battleground / Leaderboard / Rating / Race / Lobby / Teammate in the name");
					foreach (var t in types.Where(t => SafeName(t) is string n && Interesting(n)).OrderBy(t => SafeName(t)))
					{
						try
						{
							sb.AppendLine("  " + t.FullName + "  [" + string.Join(", ", t.Fields.Where(f => f.TypeInfo.IsStatic).Select(f => f.Name)) + "]");
						}
						catch (Exception ex)
						{
							sb.AppendLine("  " + SafeName(t) + "  (unreadable: " + ex.GetType().Name + ")");
						}
					}
					// The game's other assemblies: the service registry (where NetCache, with the ratings, is kept
					// in this build) is not in Assembly-CSharp.
					var names = AssemblyImageFactory.SeenAssemblies.ToList();
					sb.AppendLine();
					sb.AppendLine("== assemblies: " + string.Join(", ", names));
					foreach (string asm in names.Where(n => n != "Assembly-CSharp" && (n.IndexOf("Service", StringComparison.OrdinalIgnoreCase) >= 0 || n.StartsWith("Blizzard", StringComparison.Ordinal) || n.StartsWith("Hearthstone", StringComparison.Ordinal))))
					{
						if (OutOfTime)
						{
							sb.AppendLine("(stopped here: time limit)");
							break;
						}
						Flush(sb, path);
						var other = OtherImage(asm);
						if (other == null)
						{
							continue;
						}
						List<ITypeDefinition> otherTypes;
						try
						{
							otherTypes = other.TypeDefinitions.ToList();
						}
						catch
						{
							continue;
						}
						foreach (var t in otherTypes.Where(t => SafeName(t) is string n && (n.Contains("ServiceManager") || n.Contains("ServiceLocator") || n.EndsWith("Services", StringComparison.Ordinal))))
						{
							if (OutOfTime)
							{
								break;
							}
							sb.AppendLine();
							sb.AppendLine($"== [{asm}] {SafeName(t)} statics");
							try
							{
								foreach (var f in t.Fields.Where(f => f.TypeInfo.IsStatic))
								{
									try
									{
										object v = t.GetStaticValue<object>(f.Name);
										sb.AppendLine($"  {f.Name} = {Describe(v)}");
										if (v is IManagedObjectInstance mo)
										{
											DumpObject(sb, mo, "      ", -1);
										}
									}
									catch (Exception ex)
									{
										sb.AppendLine($"  {f.Name}: ({ex.GetType().Name})");
									}
								}
							}
							catch (Exception ex)
							{
								sb.AppendLine("  (unreadable: " + ex.GetType().Name + ")");
							}
						}
					}
					foreach (string path2 in new[] { "GameState.s_instance", "NetCache.s_instance", "GameMgr.s_instance", "SceneMgr.s_instance", "PlayerLeaderboardManager.s_instance", "BattlegroundsGuideButton.s_instance" })
					{
						sb.AppendLine();
						sb.AppendLine("== " + path2);
						DumpObject(sb, GetFrom(img, path2) as IManagedObjectInstance, "  ", 0);
						Flush(sb, path);
					}
					foreach (var t in types.Where(t => SafeName(t) is string n && (n.StartsWith("Bacon", StringComparison.Ordinal) || n.Contains("Battlegrounds"))).OrderBy(t => SafeName(t)))
					{
						if (OutOfTime)
						{
							sb.AppendLine("(stopped here: time limit)");
							break;
						}
						try
						{
							if (!t.Fields.Any(f => f.TypeInfo.IsStatic && IsInstanceField(f.Name)))
							{
								continue;
							}
						}
						catch
						{
							continue;
						}
						object inst = null;
						try
						{
							inst = t.GetStaticValue<object>(t.Fields.First(f => f.TypeInfo.IsStatic && IsInstanceField(f.Name)).Name);
						}
						catch
						{
						}
						if (inst is IManagedObjectInstance o)
						{
							sb.AppendLine();
							sb.AppendLine("== " + t.Name + " (instance)");
							// The Battlegrounds screen itself: dig deeper, the selected mode and the ratings live here.
							DumpObject(sb, o, "  ", t.Name == "BaconDisplay" ? -2 : 0);
						}
					}
					// Services the game looks up at run time (NetCache, BaconLobbyMgr...) instead of a static instance.
					sb.AppendLine();
					sb.AppendLine("== static fields of service / manager classes holding Net, Lobby, Bacon or Service objects");
					foreach (var t in types.Where(t => SafeName(t) is string n && (n.Contains("Service") || n.Contains("Locator") || n == "HearthstoneApplication" || n == "Network")).OrderBy(t => SafeName(t)))
					{
						if (OutOfTime)
						{
							sb.AppendLine("(stopped here: time limit)");
							break;
						}
						IEnumerable<IFieldDefinition> statics;
						try
						{
							statics = t.Fields.Where(f => f.TypeInfo.IsStatic).ToList();
						}
						catch
						{
							continue;
						}
						foreach (var f in statics)
						{
							try
							{
								object v = t.GetStaticValue<object>(f.Name);
								if (v is IManagedObjectInstance mo)
								{
									sb.AppendLine($"  {t.FullName}.{f.Name} = {Describe(v)}");
									if (mo.TypeDefinition.Name.Contains("Dictionary") || mo.TypeDefinition.Name.Contains("Service"))
									{
										DumpObject(sb, mo, "      ", 0);
									}
								}
							}
							catch
							{
							}
						}
					}
					var cache = GetFrom(img, "NetCache.s_instance.m_netCache") as IManagedObjectInstance;
					sb.AppendLine();
					sb.AppendLine("== NetCache.s_instance.m_netCache values");
					DumpCollection(sb, cache);
				}
			}
			catch (Exception ex)
			{
				sb.AppendLine("dump failed: " + ex);
			}
			Directory.CreateDirectory(Settings.Folder);
			File.WriteAllText(path, sb.ToString());
			// Keep each dump too, so two dumps (Solo screen, Duos screen) can be compared.
			try
			{
				File.WriteAllText(Path.Combine(Settings.Folder, $"MemoryDump-{DateTime.Now:HHmmss}.txt"), sb.ToString());
			}
			catch
			{
			}
			Log.Core.Info("memory dump written to " + path);
			return path;
		}

		private static string SafeName(ITypeDefinition t)
		{
			try
			{
				return t.FullName;
			}
			catch
			{
				return null;
			}
		}

		private static bool IsInstanceField(string name) => name == "s_instance" || name == "Instance" || name == "m_instance" || name == "s_Instance";

		private static bool Interesting(string name) =>
			new[] { "Bacon", "Battleground", "Leaderboard", "Rating", "Race", "Lobby", "Teammate" }.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);

		private static void DumpObject(StringBuilder sb, IManagedObjectInstance o, string indent, int depth)
		{
			if (OutOfTime)
			{
				return;
			}
			if (o == null)
			{
				sb.AppendLine(indent + "(null)");
				return;
			}
			foreach (var f in o.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic))
			{
				string text;
				try
				{
					object v = o.GetValue<object>(f.Name);
					text = Describe(v);
					bool deep = depth < 0 && v is IManagedObjectInstance dc && !dc.TypeDefinition.Name.StartsWith("UnityEngine", StringComparison.Ordinal)
						&& (Interesting(f.Name + dc.TypeDefinition.Name) || dc.TypeDefinition.Name.Contains("DataModel") || f.Name.IndexOf("mode", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("rating", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("duo", StringComparison.OrdinalIgnoreCase) >= 0);
					if (deep || (depth >= 0 && depth < 1 && v is IManagedObjectInstance child0 && Interesting(f.Name + child0.TypeDefinition.Name)))
					{
						sb.AppendLine($"{indent}{f.Name} = {text}");
						DumpObject(sb, (IManagedObjectInstance)v, indent + "    ", depth + 1);
						continue;
					}
				}
				catch (Exception ex)
				{
					text = "(" + ex.GetType().Name + ")";
				}
				sb.AppendLine($"{indent}{f.Name} = {text}");
			}
		}

		private static void DumpCollection(StringBuilder sb, IManagedObjectInstance cache)
		{
			if (cache == null)
			{
				sb.AppendLine("  (null)");
				return;
			}
			foreach (var f in cache.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic))
			{
				try
				{
					object v = cache.GetValue<object>(f.Name);
					if (v is Array a)
					{
						sb.AppendLine($"  {f.Name}: array of {a.Length}");
						foreach (var item in a.Cast<object>().OfType<IManagedObjectInstance>().Take(200))
						{
							sb.AppendLine("    " + item.TypeDefinition.Name + (item.TypeDefinition.Name.Contains("Bacon") ? ":" : ""));
							if (item.TypeDefinition.Name.Contains("Bacon") || item.TypeDefinition.Name.Contains("Rating"))
							{
								DumpObject(sb, item, "        ", 1);
							}
						}
					}
					else
					{
						sb.AppendLine($"  {f.Name} = {Describe(v)}");
					}
				}
				catch (Exception ex)
				{
					sb.AppendLine($"  {f.Name}: ({ex.GetType().Name})");
				}
			}
		}

		private static string Describe(object v)
		{
			switch (v)
			{
				case null:
					return "null";
				case string s:
					return "\"" + (s.Length > 80 ? s.Substring(0, 80) + "..." : s) + "\"";
				case IManagedObjectInstance o:
					string extra = "";
					try
					{
						if (o.TypeDefinition.Fields.Any(f => f.Name == "_size"))
						{
							extra = ", size " + o.GetValue<object>("_size");
							var items = o.GetValue<object>("_items") as Array;
							int size = Convert.ToInt32(o.GetValue<object>("_size"));
							if (items != null && size > 0 && size <= 12)
							{
								extra += ": [" + string.Join(", ", items.Cast<object>().Take(size).Select(x => x is IManagedObjectInstance m ? m.TypeDefinition.Name : Convert.ToString(x))) + "]";
							}
						}
					}
					catch
					{
					}
					return "<" + o.TypeDefinition.FullName + extra + ">";
				case Array a:
					return $"array[{a.Length}]" + (a.Length > 0 && a.Length <= 12 ? ": [" + string.Join(", ", a.Cast<object>().Select(x => x is IManagedObjectInstance m ? m.TypeDefinition.Name : Convert.ToString(x))) + "]" : "");
				default:
					return Convert.ToString(v);
			}
		}
	}

	/// <summary>
	/// Wraps UnitySpy values so the memory code can walk them like node["field"]["field"], index arrays,
	/// and call size(), getFields() and getBaseAddress().
	/// </summary>
	public sealed class MemNode : DynamicObject
	{
		public MemNode(object value)
		{
			Value = value;
		}

		public object Value { get; }

		public static object Wrap(object o)
		{
			if (o == null || o is string || o.GetType().IsPrimitive || o is decimal)
			{
				return o;
			}
			return new MemNode(o);
		}

		public object Field(string name)
		{
			try
			{
				switch (Value)
				{
					case IAssemblyImage image:
						return Wrap((object)image[name]);
					case ITypeDefinition type:
						return Wrap(type.GetStaticValue<object>(name));
					case IManagedObjectInstance obj:
						return Wrap(obj.GetValue<object>(name));
				}
			}
			catch
			{
			}
			return null;
		}

		public override bool TryGetIndex(GetIndexBinder binder, object[] indexes, out object result)
		{
			result = null;
			if (indexes.Length != 1)
			{
				return true;
			}
			if (indexes[0] is string name)
			{
				result = Field(name);
				return true;
			}
			if (Value is Array array)
			{
				long i = Convert.ToInt64(indexes[0]);
				result = (i >= 0 && i < array.Length) ? Wrap(array.GetValue(i)) : null;
			}
			return true;
		}

		public override bool TryInvokeMember(InvokeMemberBinder binder, object[] args, out object result)
		{
			switch (binder.Name)
			{
				case "size":
					result = (uint)(Value is Array a ? a.Length : 0);
					return true;
				case "getClass":
					result = this;
					return true;
				case "getFields":
					result = (Value as IManagedObjectInstance)?.TypeDefinition.Fields.Where(f => !f.TypeInfo.IsStatic).Select(f => f.Name).ToList()
						?? (Value as ITypeDefinition)?.Fields.Select(f => f.Name).ToList()
						?? new List<string>();
					return true;
				case "getBaseAddress":
					result = (Value as MemoryObject)?.Address.ToInt64() ?? 0L;
					return true;
			}
			result = null;
			return false;
		}

		public override bool TryGetMember(GetMemberBinder binder, out object result)
		{
			result = binder.Name == "ClassName" ? (Value as IManagedObjectInstance)?.TypeDefinition.Name ?? (Value as ITypeDefinition)?.Name : null;
			return true;
		}

		public override bool TryConvert(ConvertBinder binder, out object result)
		{
			if (binder.Type.IsInstanceOfType(Value))
			{
				result = Value;
				return true;
			}
			result = null;
			return binder.Type.IsClass;
		}

		public override string ToString() => Value?.ToString() ?? "null";
	}
}
