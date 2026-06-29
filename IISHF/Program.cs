namespace IISHF
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Prevent ThreadPool ramp-up lag under sudden traffic spikes
            ThreadPool.SetMinThreads(50, 50);

            CreateHostBuilder(args).Build().Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureUmbracoDefaults()
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStaticWebAssets();
                    webBuilder.UseStartup<Startup>();
                });
    }
}
