using UCS.Core;
using UCS.Helpers;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class LoggerTests
{
    [Fact]
    public void WriteCenter_writes_one_plain_line_when_output_is_redirected()
    {
        ConfigurationManager.AppSettings ??= new Dictionary<string, string>();
        ConfigurationManager.AppSettings["LogLevel"] = "0";

        const string bannerLine =
            "A deliberately long HBS banner line for a zero-width headless console.";
        TextWriter originalOutput = Console.Out;
        using StringWriter redirectedOutput = new();

        try
        {
            Console.SetOut(redirectedOutput);
            Logger.WriteCenter(bannerLine);
        }
        finally
        {
            Console.SetOut(originalOutput);
        }

        Assert.Equal(bannerLine + Environment.NewLine, redirectedOutput.ToString());
    }
}
