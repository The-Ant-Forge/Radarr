using System;
using System.Collections.Generic;
using FizzWare.NBuilder;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.AutoTagging;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Collections;
using NzbDrone.Core.Movies.Commands;
using NzbDrone.Core.Movies.Credits;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MovieTests
{
    [TestFixture]
    public class RefreshMovieServiceFixture : CoreTest<RefreshMovieService>
    {
        private MovieMetadata _movie;
        private MovieCollection _movieCollection;
        private Movie _existingMovie;

        [SetUp]
        public void Setup()
        {
            _movie = Builder<MovieMetadata>.CreateNew()
                .With(s => s.Status = MovieStatusType.Released)
                .Build();

            _movieCollection = Builder<MovieCollection>.CreateNew()
                .Build();

            _existingMovie = Builder<Movie>.CreateNew()
                .With(s => s.MovieMetadata.Value.Status = MovieStatusType.Released)
                .Build();

            Mocker.GetMock<IMovieService>()
                  .Setup(s => s.GetMovie(_movie.Id))
                  .Returns(_existingMovie);

            Mocker.GetMock<IMovieMetadataService>()
                  .Setup(s => s.Get(_movie.Id))
                  .Returns(_movie);

            Mocker.GetMock<IAddMovieCollectionService>()
                  .Setup(v => v.AddMovieCollection(It.IsAny<MovieCollection>()))
                  .Returns(_movieCollection);

            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetMovieInfo(It.IsAny<int>()))
                  .Callback<int>((i) => { throw new MovieNotFoundException(i); });

            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetBulkMovieInfo(It.IsAny<List<int>>()))
                  .Returns(new List<MovieMetadata>());

            Mocker.GetMock<IRootFolderService>()
                  .Setup(s => s.GetBestRootFolderPath(It.IsAny<string>(), null))
                  .Returns(string.Empty);

            Mocker.GetMock<IAutoTaggingService>()
                .Setup(s => s.GetTagChanges(_existingMovie))
                .Returns(new AutoTaggingChanges());
        }

        private void GivenNewMovieInfo(MovieMetadata movie)
        {
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetMovieInfo(_movie.TmdbId))
                  .Returns(new Tuple<MovieMetadata, List<Credit>>(movie, new List<Credit>()));
        }

        [Test]
        public void should_update_imdb_id_if_changed()
        {
            var newMovieInfo = _movie.JsonClone();
            newMovieInfo.ImdbId = _movie.ImdbId + 1;

            GivenNewMovieInfo(newMovieInfo);

            Subject.Execute(new RefreshMovieCommand(new List<int> { _movie.Id }));

            Mocker.GetMock<IMovieMetadataService>()
                .Verify(v => v.Upsert(It.Is<MovieMetadata>(s => s.ImdbId == newMovieInfo.ImdbId)));
        }

        [Test]
        public void should_log_error_if_tmdb_id_not_found()
        {
            Subject.Execute(new RefreshMovieCommand(new List<int> { _movie.Id }));

            Mocker.GetMock<IMovieMetadataService>()
                .Verify(v => v.Upsert(It.Is<MovieMetadata>(s => s.Status == MovieStatusType.Deleted)), Times.Once());

            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public void should_update_if_tmdb_id_changed()
        {
            var newMovieInfo = _movie.JsonClone();
            newMovieInfo.TmdbId = _movie.TmdbId + 1;

            GivenNewMovieInfo(newMovieInfo);

            Subject.Execute(new RefreshMovieCommand(new List<int> { _movie.Id }));

            Mocker.GetMock<IMovieMetadataService>()
                .Verify(v => v.Upsert(It.Is<MovieMetadata>(s => s.TmdbId == newMovieInfo.TmdbId)));

            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_mark_as_deleted_if_tmdb_id_not_found()
        {
            Subject.Execute(new RefreshMovieCommand(new List<int> { _movie.Id }));

            Mocker.GetMock<IMovieMetadataService>()
                .Verify(v => v.Upsert(It.Is<MovieMetadata>(s => s.Status == MovieStatusType.Deleted)), Times.Once());

            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public void should_not_remark_as_deleted_if_tmdb_id_not_found()
        {
            _movie.Status = MovieStatusType.Deleted;

            Subject.Execute(new RefreshMovieCommand(new List<int> { _movie.Id }));

            Mocker.GetMock<IMovieMetadataService>()
                .Verify(v => v.Upsert(It.IsAny<MovieMetadata>()), Times.Never());

            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public void should_use_monitored_movies_when_refresh_monitored_only_enabled()
        {
            Mocker.GetMock<IConfigService>()
                .Setup(s => s.RefreshMonitoredOnly)
                .Returns(true);

            Mocker.GetMock<IMovieService>()
                .Setup(s => s.GetMonitoredMovies())
                .Returns(new List<Movie>());

            Subject.Execute(new RefreshMovieCommand { Trigger = CommandTrigger.Manual });

            Mocker.GetMock<IMovieService>()
                .Verify(v => v.GetMonitoredMovies(), Times.Once());

            Mocker.GetMock<IMovieService>()
                .Verify(v => v.GetAllMovies(), Times.Never());
        }

        [Test]
        public void should_use_all_movies_when_refresh_monitored_only_disabled()
        {
            Mocker.GetMock<IConfigService>()
                .Setup(s => s.RefreshMonitoredOnly)
                .Returns(false);

            Mocker.GetMock<IMovieService>()
                .Setup(s => s.GetAllMovies())
                .Returns(new List<Movie>());

            Subject.Execute(new RefreshMovieCommand { Trigger = CommandTrigger.Manual });

            Mocker.GetMock<IMovieService>()
                .Verify(v => v.GetAllMovies(), Times.Once());

            Mocker.GetMock<IMovieService>()
                .Verify(v => v.GetMonitoredMovies(), Times.Never());
        }

        [Test]
        public void should_deduplicate_scan_paths()
        {
            var sharedPath = @"C:\Test\Movies\Shared".AsOsAgnostic();

            var movie1 = Builder<Movie>.CreateNew()
                .With(s => s.Id = 1)
                .With(s => s.Path = sharedPath)
                .With(s => s.MovieMetadata.Value.Status = MovieStatusType.Released)
                .Build();

            var movie2 = Builder<Movie>.CreateNew()
                .With(s => s.Id = 2)
                .With(s => s.Path = sharedPath)
                .With(s => s.MovieMetadata.Value.Status = MovieStatusType.Released)
                .Build();

            Mocker.GetMock<IMovieService>()
                .Setup(s => s.GetAllMovies())
                .Returns(new List<Movie> { movie1, movie2 });

            Mocker.GetMock<IProvideMovieInfo>()
                .Setup(s => s.GetBulkMovieInfo(It.IsAny<List<int>>()))
                .Returns(new List<MovieMetadata> { movie1.MovieMetadata.Value });

            Mocker.GetMock<IAutoTaggingService>()
                .Setup(s => s.GetTagChanges(It.IsAny<Movie>()))
                .Returns(new AutoTaggingChanges());

            Subject.Execute(new RefreshMovieCommand { Trigger = CommandTrigger.Manual });

            Mocker.GetMock<IDiskScanService>()
                .Verify(v => v.Scan(It.IsAny<Movie>()), Times.Once());
        }
    }
}
