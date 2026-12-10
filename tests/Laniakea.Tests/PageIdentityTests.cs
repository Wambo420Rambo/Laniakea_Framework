using Laniakea.Model;

namespace Laniakea.Tests;

/// <summary>Pages are identity objects; their lazy handles must not change a dictionary key.</summary>
public sealed class PageIdentityTests
{
    public sealed class Sample
    {
        [Page("First")] [Section("One")] [Toggle] public bool On;
        [Page("Second")]
        [Tab("Left")] [Section("Two")] [Toggle] public bool Left;
    }

    [Fact]
    public void A_page_keeps_its_hash_and_dictionary_key_after_its_lazy_lookups()
    {
        var model = MenuModel.Build(new Sample());
        var page = model.Pages.Single(candidate => candidate.Name == "Second");
        var hash = page.GetHashCode();
        var keyed = new Dictionary<Page, int> { [page] = 1 };

        _ = page.Handle;
        Assert.Equal(hash, page.GetHashCode());

        Assert.NotEmpty(page.TabIds);
        Assert.Equal(hash, page.GetHashCode());
        Assert.True(keyed.TryGetValue(page, out var value));
        Assert.Equal(1, value);
    }
}
