using NUnit.Framework;

namespace Spring.Dao.Support;

/// <summary>
/// <see cref="ChainedPersistenceExceptionTranslator"/> answers with the first translation.
/// </summary>
[TestFixture]
public class ChainedPersistenceExceptionTranslatorTests
{
    private sealed class Translator(DataAccessException answer) : IPersistenceExceptionTranslator
    {
        public DataAccessException TranslateExceptionIfPossible(Exception ex) => answer;
    }

    [Test]
    public void ATranslatorThatDoesNotKnowTheExceptionKeepsAnEarlierTranslation()
    {
        DataAccessException translation = new DataAccessResourceFailureException("known");

        Assert.That(Translate(null, translation, null), Is.SameAs(translation));
    }

    [Test]
    public void TheFirstOfTwoTranslationsWins()
    {
        DataAccessException first = new DataAccessResourceFailureException("first");

        Assert.That(Translate(first, new DataAccessResourceFailureException("second")), Is.SameAs(first));
    }

    [Test]
    public void AnExceptionThatNoTranslatorKnowsHasNoTranslation()
    {
        Assert.That(Translate(null, null), Is.Null);
    }

    private static DataAccessException Translate(params DataAccessException[] answers)
    {
        ChainedPersistenceExceptionTranslator chain = new();
        foreach (DataAccessException answer in answers)
        {
            chain.AddTranslator(new Translator(answer));
        }

        return chain.TranslateExceptionIfPossible(new TimeoutException());
    }
}
