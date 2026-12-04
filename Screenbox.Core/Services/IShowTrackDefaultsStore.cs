using System.Collections.Generic;
using System.Threading.Tasks;
using Screenbox.Core.Models;

namespace Screenbox.Core.Services;

/// <summary>Durable storage for the audio and subtitle tracks each show starts with.</summary>
public interface IShowTrackDefaultsStore
{
    /// <summary>Every show that has a default.</summary>
    Task<List<ShowTrackDefaultsDto>> ListShowTrackDefaultsAsync();

    /// <summary>Saves a show's defaults, replacing what it had. A show with neither track set is removed.</summary>
    Task SaveShowTrackDefaultsAsync(ShowTrackDefaultsDto defaults);
}
