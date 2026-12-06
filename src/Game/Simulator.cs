using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using BGCompanion;

namespace RolcsysBGHelper.Game
{
	/// <summary>Odds for one fight, filled in as the simulator reports.</summary>
	public class SimResult
	{
		public double Win, Tie, Loss, WinLethal, LossLethal, DamageWon, DamageLost, MinDamageWon, MaxDamageWon, MinDamageLost, MaxDamageLost;

		/// <summary>The damage cap applied (no one in the lobby has died yet).</summary>
		public bool Capped;

		public bool Done;

		public string Error;

		public int Ms;
	}

	/// <summary>Runs the Node simulator in the background and passes battles to it.</summary>
	public static class Simulator
	{
		private static Process process;

		private static readonly object gate = new object();

		private static bool ready;

		private static int nextId;

		private static readonly Dictionary<int, Action<SimResult>> waiting = new Dictionary<int, Action<SimResult>>();

		private static readonly List<string> pending = new List<string>();

		private static DateTime nextStart = DateTime.MinValue;

		private static int crashes;

		private static bool updating;

		public static string Status { get; private set; } = "not started";

		public static string LogPath => Path.Combine(SimRuntime.Folder, "runner-log.txt");

		static Simulator()
		{
			SimRuntime.Installed += () => Restart("simulator updated");
		}

		/// <summary>Starts Node if it is not running yet (cheap to call often).</summary>
		public static void EnsureStarted()
		{
			lock (gate)
			{
				if (process != null || updating || !SimRuntime.Ready || DateTime.Now < nextStart)
				{
					return;
				}
				try
				{
					File.WriteAllText(LogPath, $"--- {DateTime.Now:yyyy-MM-dd HH:mm:ss} simulator {SimRuntime.InstalledVersion}\r\n");
				}
				catch
				{
				}
				var psi = new ProcessStartInfo(SimRuntime.NodeExe, "--max-old-space-size=1024 \"" + SimRuntime.RunnerPath + "\"")
				{
					WorkingDirectory = SimRuntime.AppDir,
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardInput = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					StandardOutputEncoding = Encoding.UTF8,
					StandardErrorEncoding = Encoding.UTF8
				};
				try
				{
					var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
					p.OutputDataReceived += (s, e) => { if (e.Data != null) OnLine(e.Data); };
					p.ErrorDataReceived += (s, e) => { if (e.Data != null) LogLine(e.Data); };
					p.Exited += (s, e) => OnExit(p);
					p.Start();
					p.BeginOutputReadLine();
					p.BeginErrorReadLine();
					try
					{
						p.PriorityClass = ProcessPriorityClass.BelowNormal;
					}
					catch
					{
					}
					process = p;
					ready = false;
					Status = "starting...";
				}
				catch (Exception ex)
				{
					Status = "could not start: " + ex.Message;
					nextStart = DateTime.Now.AddMinutes(1);
					Log.Core.Error("simulator start failed", ex);
				}
			}
		}

		/// <summary>Sends a battle; <paramref name="update"/> runs on the UI thread with each progress report.</summary>
		public static void Simulate(string battleJson, IEnumerable<string> tribes, Action<SimResult> update)
		{
			EnsureStarted();
			lock (gate)
			{
				int id = ++nextId;
				waiting[id] = update;
				var sb = new StringBuilder();
				sb.Append("{\"id\":").Append(id).Append(",\"tribes\":");
				Json.Write(sb, new List<string>(tribes ?? new string[0]), 3);
				sb.Append(",\"battle\":").Append(battleJson).Append('}');
				if (process == null)
				{
					Deliver(update, new SimResult { Error = SimRuntime.Ready ? Status : "simulator " + SimRuntime.Status, Done = true });
					waiting.Remove(id);
					return;
				}
				// Only the newest fight matters: drop older ones still waiting for Node to start.
				pending.Clear();
				pending.Add(sb.ToString());
				Flush();
			}
		}

		private static void Flush()
		{
			if (!ready || process == null)
			{
				return;
			}
			foreach (string line in pending)
			{
				try
				{
					process.StandardInput.WriteLine(line);
					process.StandardInput.Flush();
				}
				catch (Exception ex)
				{
					LogLine("write failed: " + ex.Message);
				}
			}
			pending.Clear();
		}

		private static void OnLine(string line)
		{
			if (!(MiniJson.Parse(line) is Dictionary<string, object> msg))
			{
				LogLine("? " + line);
				return;
			}
			string type = msg.TryGetValue("type", out var t) ? t as string : null;
			switch (type)
			{
				case "ready":
					LogLine("ready: " + line);
					lock (gate)
					{
						ready = true;
						crashes = 0;
						Status = $"running (simulator {Str(msg, "version")}, {Num(msg, "cards"):N0} cards)";
						Flush();
					}
					break;
				case "fatal":
					LogLine("fatal: " + Str(msg, "error"));
					Status = "failed: " + FirstLine(Str(msg, "error"));
					break;
				case "progress":
				case "result":
				case "error":
					{
						int id = (int)Num(msg, "id");
						Action<SimResult> cb;
						lock (gate)
						{
							waiting.TryGetValue(id, out cb);
							if (type != "progress")
							{
								waiting.Remove(id);
							}
						}
						if (cb == null)
						{
							return;
						}
						var r = new SimResult { Done = type != "progress" };
						if (type == "error")
						{
							r.Error = FirstLine(Str(msg, "error"));
							LogLine("error: " + Str(msg, "error"));
						}
						else if (msg.TryGetValue("result", out var o) && o is Dictionary<string, object> res)
						{
							r.Win = Num(res, "wonPercent") / 100.0;
							r.Tie = Num(res, "tiedPercent") / 100.0;
							r.Loss = Num(res, "lostPercent") / 100.0;
							r.WinLethal = Num(res, "wonLethalPercent") / 100.0;
							r.LossLethal = Num(res, "lostLethalPercent") / 100.0;
							r.DamageWon = Num(res, "averageDamageWon");
							r.DamageLost = Num(res, "averageDamageLost");
							r.MinDamageWon = Num(res, "minDamageWon");
							r.MaxDamageWon = Num(res, "maxDamageWon");
							r.MinDamageLost = Num(res, "minDamageLost");
							r.MaxDamageLost = Num(res, "maxDamageLost");
							r.Ms = (int)Num(msg, "ms");
							if (r.Done)
							{
								LogLine($"result {id}: win {r.Win:P1} tie {r.Tie:P1} loss {r.Loss:P1} ({r.Ms} ms)");
							}
						}
						Deliver(cb, r);
						break;
					}
				default:
					LogLine(line);
					break;
			}
		}

		private static void Deliver(Action<SimResult> cb, SimResult r)
		{
			var app = Application.Current;
			if (app == null)
			{
				return;
			}
			app.Dispatcher.BeginInvoke(new Action(() =>
			{
				try
				{
					cb(r);
				}
				catch (Exception ex)
				{
					Log.Core.Error("simulator result handling failed", ex);
				}
			}));
		}

		private static void OnExit(Process p)
		{
			List<Action<SimResult>> lost;
			lock (gate)
			{
				if (process != p)
				{
					return;
				}
				process = null;
				ready = false;
				lost = new List<Action<SimResult>>(waiting.Values);
				waiting.Clear();
				if (!updating)
				{
					crashes++;
					nextStart = DateTime.Now.AddSeconds(Math.Min(300, 5 * crashes * crashes));
					if (!Status.StartsWith("failed", StringComparison.Ordinal))
					{
						Status = "stopped (restarting soon)";
					}
				}
			}
			LogLine("node exited" + (SafeExitCode(p) is int code ? " with code " + code : ""));
			foreach (var cb in lost)
			{
				Deliver(cb, new SimResult { Done = true, Error = "the simulator stopped" });
			}
		}

		private static int? SafeExitCode(Process p)
		{
			try
			{
				return p.ExitCode;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>Stops Node so the simulator files can be replaced.</summary>
		public static void StopForUpdate()
		{
			lock (gate)
			{
				updating = true;
			}
			Kill();
			Thread.Sleep(300);
		}

		private static void Restart(string why)
		{
			LogLine("restart: " + why);
			Kill();
			lock (gate)
			{
				updating = false;
				nextStart = DateTime.MinValue;
				crashes = 0;
			}
		}

		/// <summary>Lets the simulator start again after an update attempt (successful or not).</summary>
		public static void Resume()
		{
			lock (gate)
			{
				updating = false;
			}
		}

		public static void Stop()
		{
			Kill();
		}

		private static void Kill()
		{
			Process p;
			lock (gate)
			{
				p = process;
				process = null;
				ready = false;
			}
			if (p == null)
			{
				return;
			}
			try
			{
				p.StandardInput.Close();
				if (!p.WaitForExit(1500))
				{
					p.Kill();
				}
			}
			catch
			{
			}
		}

		private static readonly object logGate = new object();

		private static void LogLine(string text)
		{
			lock (logGate)
			{
				try
				{
					var fi = new FileInfo(LogPath);
					if (fi.Exists && fi.Length > 2_000_000)
					{
						File.WriteAllText(LogPath, "--- log trimmed\r\n");
					}
					File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {text}\r\n");
				}
				catch
				{
				}
			}
		}

		private static string Str(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v?.ToString() ?? "" : "";

		private static double Num(Dictionary<string, object> d, string k)
		{
			if (!d.TryGetValue(k, out var v) || v == null)
			{
				return 0;
			}
			try
			{
				return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
			}
			catch
			{
				return 0;
			}
		}

		private static string FirstLine(string s)
		{
			s = s ?? "";
			int nl = s.IndexOf('\n');
			return nl > 0 ? s.Substring(0, nl).Trim() : s.Trim();
		}
	}
}
