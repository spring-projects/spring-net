namespace Spring.Messaging.Nms.Integration;

// Temporary: shows on CI what a hung test does. Removed by the next commit.
[NUnit.Framework.TestFixture]
public class TemporaryHangTests
{
    [NUnit.Framework.Test]
    public void ATestThatHangs() => Thread.Sleep(Timeout.Infinite);
}
