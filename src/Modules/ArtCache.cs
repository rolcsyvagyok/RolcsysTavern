using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BGCompanion;

/// <summary>
/// Card pictures from HearthstoneJSON, kept on disk (%AppData%\RolcsysTavern\cache\art) so they show at once,
/// with the whole lobby's pool fetched in the background at the start of a game.
/// </summary>
public static class ArtCache
{
	private static string Folder => Path.Combine(Hearthstone_Deck_Tracker.Config.AppDataPath, "cache", "art");

	private static readonly Dictionary<string, ImageSource> memory = new Dictionary<string, ImageSource>();

	private static readonly HashSet<string> queued = new HashSet<string>();

	private static readonly SemaphoreSlim slots = new SemaphoreSlim(4);

	private static HttpClient client;

	private static string ArtUrl(string id) => "https://art.hearthstonejson.com/v1/256x/" + id + ".jpg";

	private static string CardUrl(string id) => "https://art.hearthstonejson.com/v1/bgs/latest/enUS/256x/" + id + ".png";

	/// <summary>The card's art (square, 256 pixels).</summary>
	public static ImageSource Art(string id) => Get("art-" + id + ".jpg", ArtUrl(id));

	/// <summary>The whole Battlegrounds card as the game shows it.</summary>
	public static ImageSource Card(string id) => Get("card-" + id + ".png", CardUrl(id));

	/// <summary>The golden card (its id, e.g. TB_BaconUps_045): HearthstoneJSON keeps those renders as "&lt;id&gt;_triple".</summary>
	public static ImageSource GoldenCard(string goldenId) => Get("card-" + goldenId + "_triple.png", CardUrl(goldenId + "_triple"));

	private static ImageSource Get(string file, string url)
	{
		if (memory.TryGetValue(file, out var cached))
		{
			return cached;
		}
		ImageSource image = null;
		string path = Path.Combine(Folder, file);
		try
		{
			if (File.Exists(path))
			{
				var bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.StreamSource = new MemoryStream(File.ReadAllBytes(path));
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				bmp.Freeze();
				image = bmp;
			}
			else if (!File.Exists(path + ".none"))
			{
				// Not on disk yet: show it straight from the web, and keep a copy for next time.
				var bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.UriSource = new Uri(url);
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				image = bmp;
				Queue(file, url);
			}
		}
		catch
		{
			image = null;
		}
		memory[file] = image;
		return image;
	}

	/// <summary>Downloads (in the background) the pictures of these cards that are not on disk yet.</summary>
	public static void Prefetch(IReadOnlyCollection<string> cardIds)
	{
		foreach (string id in cardIds)
		{
			Queue("art-" + id + ".jpg", ArtUrl(id));
			Queue("card-" + id + ".png", CardUrl(id));
		}
	}

	/// <summary>Only the art of these cards (the stats page's pictures).</summary>
	public static void PrefetchArt(IEnumerable<string> cardIds)
	{
		foreach (string id in cardIds)
		{
			Queue("art-" + id + ".jpg", ArtUrl(id));
		}
	}

	private static void Queue(string file, string url)
	{
		string path = Path.Combine(Folder, file);
		lock (queued)
		{
			if (!queued.Add(file) || File.Exists(path) || File.Exists(path + ".none"))
			{
				return;
			}
		}
		Task.Run(async () =>
		{
			await slots.WaitAsync();
			try
			{
				Directory.CreateDirectory(Folder);
				client ??= new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
				using var response = await client.GetAsync(url);
				if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
				{
					File.WriteAllText(path + ".none", "");
					return;
				}
				response.EnsureSuccessStatusCode();
				byte[] data = await response.Content.ReadAsByteArrayAsync();
				string tmp = path + ".tmp";
				File.WriteAllBytes(tmp, data);
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				File.Move(tmp, path);
			}
			catch
			{
				lock (queued)
				{
					queued.Remove(file);
				}
			}
			finally
			{
				slots.Release();
			}
		});
	}
}
