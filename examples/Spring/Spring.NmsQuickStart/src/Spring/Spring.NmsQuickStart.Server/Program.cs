using System;
using System.Threading;
using Microsoft.Extensions.Logging;
using Spring.Context.Support;
using Spring.NmsQuickStart.Server.Gateways;

namespace Spring.NmsQuickStart.Server
{
    public class Program
    {
        static void Main(string[] args)
        {
            try
            {
                // Until LogManager has a factory, the loggers it returns write nothing.
                LogManager.LoggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

                // Using Spring's IoC container
                ContextRegistry.GetContext(); // Force Spring to load configuration
                Console.Out.WriteLine("Server listening...");
                IMarketDataService marketDataService =
                    ContextRegistry.GetContext().GetObject("MarketDataGateway") as MarketDataServiceGateway;
                ThreadStart job = new ThreadStart(marketDataService.SendMarketData);
                Thread thread = new Thread(job);
                // The job never ends, so only a background thread lets <return> quit the server.
                thread.IsBackground = true;
                thread.Start();
                Console.Out.WriteLine("--- Press <return> to quit ---");
                Console.ReadLine();
            }
            catch (Exception e)
            {
                Console.Out.WriteLine(e);
                Console.Out.WriteLine("--- Press <return> to quit ---");
                Console.ReadLine();
            }
        }
    }
}
