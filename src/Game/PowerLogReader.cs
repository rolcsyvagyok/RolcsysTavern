using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using BGCompanion;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Follows Hearthstone's Power.log on a background thread and queues the game-state lines.
	/// When it starts on a log that already has a game in it, it replays that game from its CREATE_GAME line,
	/// so the app can be opened in the middle of a match.
	/// </summary>
	public class PowerLogReader
	{
		private readonly string fileName;

		private readonly string marker;

		private readonly bool replayLastGame;

		public PowerLogReader(string fileName = "Power.log", string marker = ".DebugPrint", bool replayLastGame = true)
		{
			this.fileName = fileName;
			this.marker = marker;
			this.replayLastGame = replayLastGame;
		}

		private string Marker => marker;

		private readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>();

		private Thread thread;

		private volatile bool running;

		public string CurrentFile { get; private set; }

		public long LinesRead { get; private set; }

		public void Start()
		{
			if (running)
			{
				return;
			}
			running = true;
			thread = new Thread(Run) { IsBackground = true, Name = fileName + " reader" };
			thread.Start();
		}

		public void Stop() => running = false;

		public bool TryDequeue(out string line) => lines.TryDequeue(out line);

		/// <summary>For tests: queue a line as if it came from the log.</summary>
		public void Enqueue(string line) => lines.Enqueue(line);

		private void Run()
		{
			string file = null;
			long position = 0;
			var partial = new StringBuilder();
			// one decoder for the whole file: a letter split between two reads is kept for the next one
			var decoder = Encoding.UTF8.GetDecoder();
			DateTime lastLookup = DateTime.MinValue;
			bool loggedMissing = false;
			while (running)
			{
				try
				{
					if ((DateTime.Now - lastLookup).TotalSeconds >= 3 || file == null)
					{
						lastLookup = DateTime.Now;
						if (!Hearthstone.IsRunning)
						{
							Hearthstone.ForgetInstallFolder();
						}
						string current = Hearthstone.CurrentLog(fileName);
						if (current != null && current != file && File.Exists(current))
						{
							file = current;
							CurrentFile = current;
							position = replayLastGame ? StartOfLastGame(current) : 0;
							partial.Clear();
							decoder.Reset();
							Log.Core.Info($"reading {current} from byte {position:N0}");
							loggedMissing = false;
						}
						else if (current == null && !loggedMissing && Hearthstone.IsRunning)
						{
							loggedMissing = true;
							Log.Core.Warn($"Hearthstone is running but no {fileName} was found. If this is the first start, restart Hearthstone once.");
						}
					}
					if (file != null && File.Exists(file))
					{
						using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
						if (fs.Length < position)
						{
							position = 0;
							partial.Clear();
							decoder.Reset();
						}
						if (fs.Length > position)
						{
							fs.Seek(position, SeekOrigin.Begin);
							var buffer = new byte[Math.Min(fs.Length - position, 4 * 1024 * 1024)];
							int read = fs.Read(buffer, 0, buffer.Length);
							position += read;
							var chars = new char[decoder.GetCharCount(buffer, 0, read)];
							partial.Append(chars, 0, decoder.GetChars(buffer, 0, read, chars, 0));
							string text = partial.ToString();
							int last = text.LastIndexOf('\n');
							if (last >= 0)
							{
								foreach (string raw in text.Substring(0, last).Split('\n'))
								{
									string line = raw.TrimEnd('\r');
									if (line.IndexOf(Marker, StringComparison.Ordinal) >= 0)
									{
										lines.Enqueue(line);
										LinesRead++;
									}
								}
								partial.Clear();
								partial.Append(text.Substring(last + 1));
							}
							continue;
						}
					}
				}
				catch (IOException)
				{
				}
				catch (Exception ex)
				{
					Log.Core.Error(fileName + " reader", ex);
				}
				Thread.Sleep(100);
			}
		}

		/// <summary>Byte offset of the last CREATE_GAME line, so an open game is rebuilt from its start.</summary>
		private static long StartOfLastGame(string path)
		{
			try
			{
				using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				byte[] needle = Encoding.ASCII.GetBytes("DebugPrintPower() - CREATE_GAME");
				// Backwards in 1 MB pieces (the log reaches 80 MB by evening): each piece also takes the first bytes
				// of the one after it, so a match across the edge is found too.
				const int Piece = 1 << 20;
				long length = fs.Length;
				var buffer = new byte[Piece + needle.Length];
				for (long end = length; end > 0; end -= Piece)
				{
					long start = Math.Max(0, end - Piece);
					int count = Read(fs, start, buffer, (int)(Math.Min(length, end + needle.Length - 1) - start));
					for (int i = count - needle.Length; i >= 0; i--)
					{
						int j = 0;
						while (j < needle.Length && buffer[i + j] == needle[j])
						{
							j++;
						}
						if (j == needle.Length)
						{
							// A finished game is replayed too; the tracker notices it ended and goes back to the menu.
							return LineStart(fs, start + i);
						}
					}
				}
				return length;
			}
			catch
			{
				return 0;
			}
		}

		/// <summary>Where the line holding byte <paramref name="at"/> starts (log lines are far shorter than 4 KB).</summary>
		private static long LineStart(FileStream fs, long at)
		{
			int back = (int)Math.Min(at, 4096);
			if (back == 0)
			{
				return 0;
			}
			var bytes = new byte[back];
			int count = Read(fs, at - back, bytes, back);
			int newline = Array.LastIndexOf(bytes, (byte)'\n', count - 1, count);
			return newline >= 0 ? at - back + newline + 1 : at - back;
		}

		private static int Read(FileStream fs, long from, byte[] into, int count)
		{
			fs.Seek(from, SeekOrigin.Begin);
			int total = 0;
			while (total < count)
			{
				int n = fs.Read(into, total, count - total);
				if (n <= 0)
				{
					break;
				}
				total += n;
			}
			return total;
		}
	}
}
