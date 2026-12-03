using Windows.Foundation;
using Windows.Media.Control;

namespace AutoHibernateManager.Monitoring;

public sealed class MediaSessionMonitor : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private readonly Dictionary<GlobalSystemMediaTransportControlsSession, TypedEventHandler<GlobalSystemMediaTransportControlsSession, PlaybackInfoChangedEventArgs>> _handlers = [];

    private volatile bool _isPlaying;
    private volatile string? _error;

    public bool IsPlaying => _isPlaying;
    public string? Error => _error;
    public bool IsAvailable => Error is null;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        cancellationToken.ThrowIfCancellationRequested();
        _manager.SessionsChanged += OnSessionsChanged;
        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
        RefreshSessions();
    }

    public void Dispose()
    {
        if (_manager is not null)
        {
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }

        foreach (var (session, handler) in _handlers)
            session.PlaybackInfoChanged -= handler;
        _handlers.Clear();
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args) => RefreshSafely();

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args) => RefreshSafely();

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) => RefreshSafely();

    private void RefreshSafely()
    {
        try
        {
            RefreshSessions();
            _error = null;
        }
        catch (Exception exception)
        {
            _isPlaying = false;
            _error = exception.Message;
        }
    }

    private void RefreshSessions()
    {
        if (_manager is null)
            return;

        var sessions = _manager.GetSessions().ToHashSet();
        foreach (var removed in _handlers.Keys.Where(session => !sessions.Contains(session)).ToArray())
        {
            removed.PlaybackInfoChanged -= _handlers[removed];
            _handlers.Remove(removed);
        }

        foreach (var session in sessions)
        {
            if (_handlers.ContainsKey(session))
                continue;
            TypedEventHandler<GlobalSystemMediaTransportControlsSession, PlaybackInfoChangedEventArgs> handler = OnPlaybackInfoChanged;
            session.PlaybackInfoChanged += handler;
            _handlers.Add(session, handler);
        }

        RefreshPlaybackState();
    }

    private void RefreshPlaybackState()
    {
        _isPlaying = _handlers.Keys.Any(session =>
            session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
    }
}
