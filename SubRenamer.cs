using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shoko.Abstractions.Extensions;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Video;
using Shoko.Abstractions.Video.Enums;
using Shoko.Abstractions.Video.Relocation;

namespace SubRenamer
{
    /// <summary>
    /// 
    /// </summary>
    public partial class SubRenamer : IRelocationProvider
    {
        private ILogger<SubRenamer>? _logger;
        // ReSharper disable once InconsistentNaming
        /// <summary>
        /// 
        /// </summary>
        public Guid ID { get; } = new("1D36095B-6F4C-4224-AABA-B3041CEC6321");

        /// <inheritdoc />
        public string Name => "SubRenamer";

        /// <inheritdoc />
        public string Description => "Simple file renamer";

        /// <inheritdoc />
        public bool SupportsMoving => true;

        /// <inheritdoc />
        public bool SupportsRenaming => true;
        
        /// <summary>
        /// Plugin initialization
        /// </summary>
        /// <param name="serviceProvider"></param>
        public void Setup(IServiceProvider serviceProvider)
        {
            _logger = serviceProvider.GetService<ILogger<SubRenamer>>();
        }

        /// <inheritdoc />
        public RelocationResult GetPath(RelocationContext context)
        {
            try
            {
                var result = new RelocationResult
                {
                    ManagedFolder = GetImportFolder(context)
                };
                (result.Error, result.FileName) = GetFilename(context);
                if (result.Error != null)
                    return result;
                (result.Error, result.Path) = GetDestination(context);
                return result;
            }
            catch (Exception e)
            {
                return new RelocationResult { Error = new RelocationError(e.Message, e) };
            }
        }

        private (RelocationError?, string?) GetFilename(RelocationContext context)
        {
            _logger?.LogInformation("GetFilename");

            var finalName = "";

            var extension = Path.GetExtension(context.File.FileName);
            if (context.Series.Count == 0)
            {
                return (new RelocationError("Anime not identified"), null);
            }

            var anime = context.Series[0];

            var type = anime.Type;
            if (context.Episodes.Count == 0)
            {
                return (new RelocationError("Episode not identified"), null);
            }

            var episode = context.Episodes[0];

            var isSpecial = episode.Type != EpisodeType.Episode;

            if (anime.EpisodeCounts.Episodes == 1 && !isSpecial)
            {
                var title = episode.Titles.FirstOrDefault(t => t.Language == TitleLanguage.English)?.Value ??
                            episode.Titles.FirstOrDefault(t => t.Language == TitleLanguage.Romaji)?.Value ?? "";
                if (EpisodeRegex().IsMatch(title))
                    title = type == AnimeType.Movie ? "Complete Movie" : anime.PreferredTitle?.Value;

                finalName += title;
            }
            else
            {
                var prefix = "";
                if (isSpecial) prefix = episode.Type.ToString()[..1];

                finalName += $"{prefix}{episode.EpisodeNumber.PadZeroes(anime.EpisodeCounts.Episodes)} - ";
                var title = episode.Titles.FirstOrDefault(t => t.Language == TitleLanguage.English)?.Value ??
                            episode.Titles.FirstOrDefault(t => t.Language == TitleLanguage.Romaji)?.Value ?? "";

                finalName += title;
            }

            var groupName = "";

            try
            {
                groupName = context.Video.ReleaseInfo?.Group?.ShortName;
                groupName = groupName != null ? $" [{groupName}]" : "";
            }
            catch
            {
                _logger?.LogWarning("Release group unknown");
            }

            finalName += groupName;

            finalName = (finalName + extension).RemoveInvalidPathCharacters();
            if (_logger?.IsEnabled(LogLevel.Information) != null)
            {
                _logger?.LogInformation("FinalName = {finalName}", finalName);
            }

            return (null, finalName);
        }

        private (RelocationError?, string?) GetDestination(RelocationContext args)
        {
            _logger?.LogInformation("GetDestination");

            /*
             * dropFolder\type\romajiName [year]
             */

            if (args.Series.Count == 0)
            {
                return (new RelocationError("Anime not identified"), null);
            }

            // first determine anime type
            var anime = args.Series[0];
            // we use type as string
            var type = anime.Type.ToString();

            // now we determine anime name to use
            var romajiName = anime.PreferredTitle?.Value.RemoveInvalidPathCharacters();

            // and finally year
            var year = anime.AirDate.HasValue ? anime.AirDate.Value.Year.ToString() : "";

            var finalDest = Path.Combine(type,
                string.IsNullOrEmpty(year) ? $"{romajiName}" : $"{romajiName} [{year}]");
            if (_logger?.IsEnabled(LogLevel.Information) != null)
            {
                _logger?.LogInformation("FinalDest = {finalDest}", finalDest);
            }

            return (null, finalDest);
        }

        private IManagedFolder GetImportFolder(RelocationContext context)
        {
            var dropFolder =
                context.AvailableFolders.FirstOrDefault(a => a.DropFolderType.HasFlag(DropFolderType.Destination));
            if (dropFolder != null) return dropFolder;

            _logger?.LogError(
                "No import folders configured as drop source, picking first import folder as destination.");
            dropFolder = context.AvailableFolders[0];

            return dropFolder;
        }
        
        [GeneratedRegex("Episode \\d+")]
        private static partial Regex EpisodeRegex();
    }
}