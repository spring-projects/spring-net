using NUnit.Framework;
using Primes;

namespace Tests.EvaluationEngine
{
    [TestFixture]
    public class When_Number_is_evaluated
    {
        private const int NON_PRIME_TEST_VALUE = 35;

        private const int SQUARE_OF_PRIME_TEST_VALUE = 49;

        private const int PRIME_TEST_VALUE = 17;

        [Test]
        public void Can_Accept_Candidate_When_Prime()
        {
            var primeEvaluationEngine = new PrimeEvaluationEngine();

            Assert.That(primeEvaluationEngine.IsPrime(PRIME_TEST_VALUE), Is.True);
        }

        [Test]
        public void Can_Reject_Candidate_When_Not_Prime()
        {
            var primeEvaluationEngine = new PrimeEvaluationEngine();

            Assert.That(primeEvaluationEngine.IsPrime(NON_PRIME_TEST_VALUE), Is.False);
        }

        [Test]
        public void Can_Reject_Candidate_When_Square_Of_Prime()
        {
            var primeEvaluationEngine = new PrimeEvaluationEngine();

            Assert.That(primeEvaluationEngine.IsPrime(SQUARE_OF_PRIME_TEST_VALUE), Is.False);
        }
    }
}