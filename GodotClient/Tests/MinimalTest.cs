using GdUnit4;
using static GdUnit4.Assertions;

namespace Pocklings.GodotClient.Tests;

[TestSuite]
public class MinimalTest
{
    [TestCase]
    public void BasicMath()
    {
        AssertThat(1 + 1).IsEqual(2);
    }
}
