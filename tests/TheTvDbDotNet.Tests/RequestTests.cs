using AwesomeAssertions;
using TheTvdbDotNet.Http;

namespace TheTvDbDotNet.Tests;

public class RequestTests
{
    [Fact]
    public void A_Request_Without_Id_Or_Criteria_Is_Its_Resource()
    {
        new Request("search").BuildRequest().Should().Be("search");
    }

    [Fact]
    public void The_Id_Replaces_Its_Placeholder()
    {
        new Request("series/{id}/episodes/default", 42).BuildRequest().Should().Be("series/42/episodes/default");
    }

    [Fact]
    public void The_Id_Is_Escaped()
    {
        new Request("series/{id}", "a b/c").BuildRequest().Should().Be("series/a%20b%2Fc");
    }

    [Fact]
    public void Criteria_Become_The_Query_String_In_The_Order_They_Were_Added()
    {
        var request = new Request("search");
        request.AddCriteria("query", "show");
        request.AddCriteria("type", "series");

        request.BuildRequest().Should().Be("search?query=show&type=series");
    }

    [Fact]
    public void Criteria_Names_And_Values_Are_Escaped()
    {
        var request = new Request("search");
        request.AddCriteria("the query", "Law & Order: SVU");

        request.BuildRequest().Should().Be("search?the%20query=Law%20%26%20Order%3A%20SVU");
    }

    [Fact]
    public void A_Null_Criteria_Is_Left_Out()
    {
        var request = new Request("series/{id}/episodes/default", 1);
        request.AddCriteriaIfNotNull("page", null!);
        request.AddCriteriaIfNotNull("season", "2");

        request.BuildRequest().Should().Be("series/1/episodes/default?season=2");
    }
}
