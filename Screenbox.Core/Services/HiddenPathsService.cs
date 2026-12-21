using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Messages;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <inheritdoc cref="IHiddenPathsService"/>
public sealed class HiddenPathsService : IHiddenPathsService
{
    private readonly IHiddenPathsStore _store;
    private readonly LibraryContext _libraryContext;
    private readonly IFolderStatsService _folderStatsService;
    private readonly ILogger<HiddenPathsService> _logger;
    private bool _isLoaded;

    public HiddenPathsService(IHiddenPathsStore store, LibraryContext libraryContext, IFolderStatsService folderStatsService,
        ILogger<HiddenPathsService> logger)
    {
        _store = store;
        _libraryContext = libraryContext;
        _folderStatsService = folderStatsService;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        if (_isLoaded) return;
        try
        {
            HiddenPaths hidden = new(await _store.ListHiddenPathsAsync());

            // Another call may have finished first, and something may have been hidden since.
            if (_isLoaded) return;
            _isLoaded = true;
            if (hidden.Paths.Count > 0) Apply(hidden);
        }
        catch (Exception e)
        {
            // The library still works with everything showing, and the next call tries again.
            _logger.LogError(e, "Failed to read what is hidden from the library.");
        }
    }

    /// <inheritdoc/>
    public async Task<bool> SetHiddenAsync(string path, bool isHidden)
    {
        await LoadAsync();
        try
        {
            await _store.SetPathHiddenAsync(path, isHidden);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to save what is hidden from the library.");
            WeakReferenceMessenger.Default.Send(new NotificationMessage(NotificationLevel.Error, NotificationKind.None, message: e.Message));
            return false;
        }

        Apply(_libraryContext.Hidden.With(path, isHidden));
        return true;
    }

    private void Apply(HiddenPaths hidden)
    {
        // Before the videos: whoever hears that those have changed reads what is hidden, and counts the folders again.
        _folderStatsService.Invalidate();
        _libraryContext.Hidden = hidden;
        _libraryContext.Videos = _libraryContext.Videos.Without(hidden);
    }
}
