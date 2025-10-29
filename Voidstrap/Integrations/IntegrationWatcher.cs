using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Voidstrap.Models;

namespace Voidstrap.Integrations;

public class IntegrationWatcher : IDisposable
{
	private readonly ActivityWatcher _activityWatcher;

	private readonly Dictionary<int, CustomIntegration> _activeIntegrations = new Dictionary<int, CustomIntegration>();

	public IntegrationWatcher(ActivityWatcher activityWatcher)
	{
		_activityWatcher = activityWatcher;
		_activityWatcher.OnGameJoin += OnGameJoin;
		_activityWatcher.OnGameLeave += OnGameLeave;
	}

	private void OnGameJoin(object? sender, EventArgs e)
	{
		if (!_activityWatcher.InGame)
		{
			return;
		}
		long placeId = _activityWatcher.Data.PlaceId;
		foreach (CustomIntegration customIntegration in App.Settings.Prop.CustomIntegrations)
		{
			if (customIntegration.SpecifyGame && !(customIntegration.GameID != placeId.ToString()))
			{
				LaunchIntegration(customIntegration);
			}
		}
	}

	private void OnGameLeave(object? sender, EventArgs e)
	{
		foreach (int item in _activeIntegrations.Keys.ToList())
		{
			if (_activeIntegrations[item].AutoCloseOnGame)
			{
				TerminateProcess(item);
				_activeIntegrations.Remove(item);
			}
		}
	}

	private void LaunchIntegration(CustomIntegration integration)
	{
		try
		{
			Process process = Process.Start(new ProcessStartInfo
			{
				FileName = integration.Location,
				Arguments = integration.LaunchArgs.Replace("\r\n", " "),
				WorkingDirectory = Path.GetDirectoryName(integration.Location),
				UseShellExecute = true
			});
			if (process != null)
			{
				App.Logger.WriteLine("IntegrationWatcher::LaunchIntegration", $"Integration '{integration.Name}' launched for game ID '{integration.GameID}' (PID {process.Id}).");
				_activeIntegrations[process.Id] = integration;
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("IntegrationWatcher::LaunchIntegration", "Failed to launch integration '" + integration.Name + "': " + ex.Message);
		}
	}

	private void TerminateProcess(int pid)
	{
		try
		{
			Process.GetProcessById(pid).Kill();
			App.Logger.WriteLine("IntegrationWatcher::TerminateProcess", $"Terminated integration process (PID {pid}).");
		}
		catch (Exception)
		{
			App.Logger.WriteLine("IntegrationWatcher::TerminateProcess", $"Failed to terminate process (PID {pid}), likely already exited.");
		}
	}

	public void Dispose()
	{
		foreach (int key in _activeIntegrations.Keys)
		{
			TerminateProcess(key);
		}
		_activeIntegrations.Clear();
		GC.SuppressFinalize(this);
	}
}
