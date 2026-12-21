using Screenbox.Core.Enums;
using Screenbox.Strings;

namespace Screenbox.Helpers;

/// <summary>The genres' names in the app's language.</summary>
internal static class GenreNames
{
    public static string Get(MediaGenre genre) => genre switch
    {
        MediaGenre.Action => Resources.MediaGenreAction,
        MediaGenre.Adventure => Resources.MediaGenreAdventure,
        MediaGenre.Animation => Resources.MediaGenreAnimation,
        MediaGenre.Comedy => Resources.MediaGenreComedy,
        MediaGenre.Crime => Resources.MediaGenreCrime,
        MediaGenre.Documentary => Resources.MediaGenreDocumentary,
        MediaGenre.Drama => Resources.MediaGenreDrama,
        MediaGenre.Family => Resources.MediaGenreFamily,
        MediaGenre.Fantasy => Resources.MediaGenreFantasy,
        MediaGenre.History => Resources.MediaGenreHistory,
        MediaGenre.Horror => Resources.MediaGenreHorror,
        MediaGenre.Kids => Resources.MediaGenreKids,
        MediaGenre.MagicalGirl => Resources.MediaGenreMagicalGirl,
        MediaGenre.Mecha => Resources.MediaGenreMecha,
        MediaGenre.Music => Resources.MediaGenreMusic,
        MediaGenre.Mystery => Resources.MediaGenreMystery,
        MediaGenre.News => Resources.MediaGenreNews,
        MediaGenre.Psychological => Resources.MediaGenrePsychological,
        MediaGenre.Reality => Resources.MediaGenreReality,
        MediaGenre.Romance => Resources.MediaGenreRomance,
        MediaGenre.ScienceFiction => Resources.MediaGenreScienceFiction,
        MediaGenre.SliceOfLife => Resources.MediaGenreSliceOfLife,
        MediaGenre.Soap => Resources.MediaGenreSoap,
        MediaGenre.Sports => Resources.MediaGenreSports,
        MediaGenre.Supernatural => Resources.MediaGenreSupernatural,
        MediaGenre.TalkShow => Resources.MediaGenreTalkShow,
        MediaGenre.Thriller => Resources.MediaGenreThriller,
        MediaGenre.War => Resources.MediaGenreWar,
        MediaGenre.Western => Resources.MediaGenreWestern,
        _ => string.Empty
    };
}
