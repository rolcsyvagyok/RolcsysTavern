using System;
using System.Globalization;
using System.IO;
using System.Text;
using Hearthstone_Deck_Tracker;

namespace BGCompanion;

public class FileLogger
{
	private string _folder;

	private readonly int _retainedDays;

	private readonly LogLevel _minLevel;

	private StreamWriter _writer;

	private DateTime _currentDate;

	private static FileLogger _instance;

	public static FileLogger Instance
	{
		get
		{
			if (_instance == null)
			{
				Initialize(LogLevel.Info);
			}
			return _instance;
		}
	}

	private FileLogger(string folder, LogLevel minLevel, int retainedDays)
	{
		_folder = folder;
		_minLevel = minLevel;
		_retainedDays = Math.Max(1, retainedDays);
		EnsureFolder();
		OpenWriterForDate(DateTime.Now.Date);
		CleanupOldFiles();
	}

	public static void Initialize(LogLevel minLevel = LogLevel.Debug, int retainedDays = 5)
	{
		if (_instance == null)
		{
			_instance = new FileLogger(Path.Combine(Config.AppDataPath, "BGCompanion"), minLevel, retainedDays);
		}
	}

	private void EnsureFolder()
	{
		try
		{
			if (!Directory.Exists(_folder))
			{
				Directory.CreateDirectory(_folder);
			}
		}
		catch
		{
			_folder = Path.GetTempPath();
		}
	}

	private string GetLogFileName(DateTime date)
	{
		return Path.Combine(_folder, string.Format(CultureInfo.InvariantCulture, "BGCompanion-{0:yyyy-MM-dd}.log", date));
	}

	private void OpenWriterForDate(DateTime date)
	{
		if (_writer != null)
		{
			try
			{
				_writer.Flush();
				_writer.Close();
				_writer.Dispose();
			}
			catch
			{
			}
			_writer = null;
		}
		_currentDate = date.Date;
		FileStream stream = new FileStream(GetLogFileName(_currentDate), FileMode.Append, FileAccess.Write, FileShare.Read);
		_writer = new StreamWriter(stream, Encoding.UTF8)
		{
			AutoFlush = true
		};
	}

	private void RotateIfNeeded()
	{
		DateTime date = DateTime.Now.Date;
		if (date != _currentDate)
		{
			OpenWriterForDate(date);
			CleanupOldFiles();
		}
	}

	private void CleanupOldFiles()
	{
		try
		{
			string[] files = Directory.GetFiles(_folder, "BGCompanion-*.log");
			DateTime dateTime = DateTime.Now.Date.AddDays(-_retainedDays);
			string[] array = files;
			foreach (string path in array)
			{
				try
				{
					if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path).Substring("BGCompanion-".Length), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result) && result.Date < dateTime)
					{
						File.Delete(path);
					}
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

	public void Log(LogLevel level, string message, Exception ex = null)
	{
		if (level < _minLevel)
		{
			return;
		}
		try
		{
			RotateIfNeeded();
			string empty = string.Empty;
			string text = DateTime.Now.ToString("yyyy'-'MM'-'dd '|' HH':'mm':'ss", CultureInfo.InvariantCulture);
			empty = empty + "[" + text + "] [" + level.ToString().ToUpperInvariant() + "] " + message;
			if (ex != null)
			{
				empty = empty + " | Exception: " + ex.GetType().FullName + " - " + ex.Message;
				if (ex.StackTrace != null)
				{
					empty = empty + "\n" + ex.StackTrace;
				}
			}
			_writer?.WriteLine(empty);
		}
		catch
		{
		}
	}

	public void Debug(string message)
	{
		Log(LogLevel.Debug, message);
	}

	public void Info(string message)
	{
		Log(LogLevel.Info, message);
	}

	public void Warn(string message)
	{
		Log(LogLevel.Warn, message);
	}

	public void Error(string message, Exception ex = null)
	{
		Log(LogLevel.Error, message, ex);
	}

	public void Clean()
	{
		try
		{
			_writer?.Flush();
			_writer?.Close();
			_writer?.Dispose();
		}
		catch
		{
		}
		_writer = null;
		_instance = null;
	}
}
