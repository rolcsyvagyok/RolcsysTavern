using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Cuts Hearthstone's connection so it rejoins and skips the fight, the way HsReconnectTool does: an outbound
	/// firewall block for a random min..max seconds, or (if the rule can't be made) deleting the game's TCP
	/// connections. Runs in a second, elevated copy of the app (<c>--reconnect min max exe</c>), started by
	/// <see cref="Hearthstone.Reconnect"/>, since both need admin.
	/// </summary>
	public static class Reconnect
	{
		private const string Rule = "BobsGrottoReconnect";

		private const int GameServerPort = 3724;

		public static int Run(int min, int max, string exe)
		{
			max = Math.Max(min, max);
			int ms = new Random().Next(min * 1000, max * 1000 + 1);
			Netsh($"delete rule name={Rule}"); // one left by a run that was cut off
			// Only the game server (TCP 3724, seen in GameNetLogger.log): blocking all the exe's traffic, as
			// HsReconnectTool does, also cuts Battle.net (Bnet_OnDisconnected) and the game goes to FATAL_ERROR.
			if (Netsh($"add rule name={Rule} dir=out action=block program=\"{exe}\" protocol=TCP remoteport={GameServerPort} enable=yes") == 0)
			{
				try
				{
					Thread.Sleep(ms);
				}
				finally
				{
					Netsh($"delete rule name={Rule}");
				}
				return 0;
			}
			return CloseConnections() > 0 ? 0 : 1;
		}

		private static int Netsh(string args)
		{
			using var p = Process.Start(new ProcessStartInfo("netsh", "advfirewall firewall " + args) { UseShellExecute = false, CreateNoWindow = true });
			p.WaitForExit();
			return p.ExitCode;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct TcpRowOwnerPid
		{
			public uint State, LocalAddr, LocalPort, RemoteAddr, RemotePort, OwningPid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct TcpRow
		{
			public uint State, LocalAddr, LocalPort, RemoteAddr, RemotePort;
		}

		[DllImport("iphlpapi.dll")]
		private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int ipVersion, int tableClass, uint reserved);

		[DllImport("iphlpapi.dll")]
		private static extern uint SetTcpEntry(ref TcpRow row);

		private const int AfInet = 2, TcpTableOwnerPidAll = 5;

		private const uint DeleteTcb = 12;

		/// <summary>Deletes Hearthstone's IPv4 TCP connections to the game server (port 3724), leaving Battle.net alone.</summary>
		private static int CloseConnections()
		{
			var pids = Process.GetProcessesByName("Hearthstone").Select(p => (uint)p.Id).ToArray();
			int size = 0;
			GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidAll, 0);
			IntPtr buf = Marshal.AllocHGlobal(size);
			int closed = 0;
			try
			{
				if (GetExtendedTcpTable(buf, ref size, false, AfInet, TcpTableOwnerPidAll, 0) != 0)
				{
					return 0;
				}
				int count = Marshal.ReadInt32(buf);
				int rowSize = Marshal.SizeOf<TcpRowOwnerPid>();
				for (int i = 0; i < count; i++)
				{
					var r = Marshal.PtrToStructure<TcpRowOwnerPid>(buf + 4 + i * rowSize);
					// addresses and ports are in network order: the first octet / high port byte is the low byte
					int port = (int)(((r.RemotePort & 0xFF) << 8) | ((r.RemotePort >> 8) & 0xFF));
					if (!pids.Contains(r.OwningPid) || port != GameServerPort || r.RemoteAddr == 0 || (r.RemoteAddr & 0xFF) == 127)
					{
						continue;
					}
					var row = new TcpRow { State = DeleteTcb, LocalAddr = r.LocalAddr, LocalPort = r.LocalPort, RemoteAddr = r.RemoteAddr, RemotePort = r.RemotePort };
					if (SetTcpEntry(ref row) == 0)
					{
						closed++;
					}
				}
			}
			finally
			{
				Marshal.FreeHGlobal(buf);
			}
			return closed;
		}
	}
}
