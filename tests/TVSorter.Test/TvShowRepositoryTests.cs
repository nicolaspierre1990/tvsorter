using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Data;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Storage;
using Xunit;

namespace TVSorter.Test;

public class TvShowRepositoryTests
{
    private readonly IStorageProvider storageProvider = Substitute.For<IStorageProvider>();

    private readonly IDataProvider dataProvider = Substitute.For<IDataProvider>();

    private readonly Settings settings = new() { LockShowsWithNoEpisodes = true };

    private readonly TvShowRepository repository;

    public TvShowRepositoryTests()
    {
        storageProvider.Settings.Returns(settings);
        repository = new TvShowRepository(storageProvider, dataProvider, NullLogger<TvShowRepository>.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    ///     A show that was updated, with one episode that aired the given number of days ago.
    /// </summary>
    private static TvShow ShowWithEpisodeAired(int daysAgo) => new()
    {
        TvdbId = 1,
        Name = "Alpha",
        LastUpdated = DateTime.UtcNow,
        Episodes = [new Episode { TvdbId = "11", FirstAir = DateTime.Today.AddDays(-daysAgo) }],
    };

    [Fact]
    public void AShowFromASearchResultHasDefaultData()
    {
        var result = new TvShow { TvdbId = 7, Name = "Alpha", FolderName = "Alpha Folder", Locked = true };

        var show = repository.FromSearchResult(result);

        show.Should().NotBeSameAs(result);
        show.TvdbId.Should().Be(7);
        show.Name.Should().Be("Alpha");
        show.FolderName.Should().Be("Alpha Folder");
        show.Locked.Should().BeFalse();
        show.AlternateNames.Should().BeEmpty();
        show.LastUpdated.Should().Be(DateTime.MinValue);
        show.UseCustomFormat.Should().BeFalse();
        show.UseCustomDestination.Should().BeFalse();
        show.UseDvdOrder.Should().BeFalse();
        show.CustomFormat.Should().BeEmpty();
        show.CustomDestinationDir.Should().BeEmpty();
        show.Banner.Should().BeEmpty();
    }

    [Fact]
    public async Task ShowsAreReadSavedAndDeletedInTheStorage()
    {
        var show = new TvShow { TvdbId = 1, Name = "Alpha" };
        storageProvider.LoadTvShowsAsync(Arg.Any<CancellationToken>()).Returns([show]);

        (await repository.GetTvShowsAsync(Token)).Should().Equal(show);

        await repository.SaveAsync(show, Token);
        await storageProvider.Received(1).SaveShowAsync(show, Arg.Any<CancellationToken>());

        await repository.DeleteAsync(show, Token);
        await storageProvider.Received(1).RemoveShowAsync(show, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ASearchIsDoneByTheDataProvider()
    {
        var found = new List<TvShow> { new() { TvdbId = 1, Name = "Alpha" } };
        dataProvider.SearchShowAsync("alpha", Arg.Any<CancellationToken>()).Returns(found);

        (await repository.SearchShowAsync("alpha", Token)).Should().BeSameAs(found);
    }

    [Fact]
    public async Task AnUpdateReadsTheShowAndSavesIt()
    {
        var show = ShowWithEpisodeAired(daysAgo: 2);

        var updated = await repository.UpdateAsync(show, Token);

        updated.Should().BeSameAs(show);
        Received.InOrder(() =>
        {
            dataProvider.UpdateShowAsync(show, Arg.Any<CancellationToken>());
            storageProvider.SaveShowAsync(show, Arg.Any<CancellationToken>());
        });
        show.Locked.Should().BeFalse("an episode aired in the last three weeks");
    }

    [Fact]
    public async Task AShowWithoutRecentEpisodesIsLockedByAnUpdate()
    {
        var show = ShowWithEpisodeAired(daysAgo: 30);

        await repository.UpdateAsync(show, Token);

        show.Locked.Should().BeTrue();
    }

    [Fact]
    public async Task AShowIsNotLockedWhenTheSettingIsOffOrItWasNeverUpdated()
    {
        var neverUpdated = ShowWithEpisodeAired(daysAgo: 30);
        neverUpdated.LastUpdated = DateTime.MinValue;
        await repository.UpdateAsync(neverUpdated, Token);
        neverUpdated.Locked.Should().BeFalse();

        settings.LockShowsWithNoEpisodes = false;
        var show = ShowWithEpisodeAired(daysAgo: 30);
        await repository.UpdateAsync(show, Token);
        show.Locked.Should().BeFalse();
    }

    [Fact]
    public async Task AFailedUpdateIsNotSaved()
    {
        var show = ShowWithEpisodeAired(daysAgo: 2);
        dataProvider.UpdateShowAsync(show, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("TheTVDB is down")));

        var update = () => repository.UpdateAsync(show, Token);

        await update.Should().ThrowAsync<InvalidOperationException>();
        await storageProvider.DidNotReceiveWithAnyArgs().SaveShowAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdatingShowsSavesEachAndLocksTheOnesWithoutRecentEpisodes()
    {
        var recent = ShowWithEpisodeAired(daysAgo: 2);
        var old = ShowWithEpisodeAired(daysAgo: 30);
        old.TvdbId = 2;
        IList<TvShow> shows = [recent, old];
        dataProvider.UpdateShowsAsync(shows, Arg.Any<CancellationToken>()).Returns(shows);

        await repository.UpdateShowsAsync(shows, Token);

        await storageProvider.Received(1).SaveShowAsync(recent, Arg.Any<CancellationToken>());
        await storageProvider.Received(1).SaveShowAsync(old, Arg.Any<CancellationToken>());
        recent.Locked.Should().BeFalse();
        old.Locked.Should().BeTrue();
    }

    [Fact]
    public void TheEventsOfTheStorageArePassedOn()
    {
        var show = new TvShow { TvdbId = 1, Name = "Alpha" };
        var raised = new List<string>();

        // Nobody listens yet.
        storageProvider.TvShowAdded += Raise.EventWith(new TvShowEventArgs(show));
        storageProvider.TvShowChanged += Raise.EventWith(new TvShowEventArgs(show));
        storageProvider.TvShowRemoved += Raise.EventWith(new TvShowEventArgs(show));

        repository.TvShowAdded += (_, e) => raised.Add("added " + e.TvShow.Name);
        repository.TvShowChanged += (_, e) => raised.Add("changed " + e.TvShow.Name);
        repository.TvShowRemoved += (_, e) => raised.Add("removed " + e.TvShow.Name);

        storageProvider.TvShowAdded += Raise.EventWith(new TvShowEventArgs(show));
        storageProvider.TvShowChanged += Raise.EventWith(new TvShowEventArgs(show));
        storageProvider.TvShowRemoved += Raise.EventWith(new TvShowEventArgs(show));

        raised.Should().Equal("added Alpha", "changed Alpha", "removed Alpha");
    }
}
