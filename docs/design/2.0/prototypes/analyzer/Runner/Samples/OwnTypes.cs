// Sample analysed by the runner: NOPE's own types. A line with an expectation comment must be reported; no other line may be.
using System;
using System.Threading.Tasks;
using NOPE;

public interface ISaveService
{
    Result<int, Error> Save(string slot);
    Task<Result<int, Error>> SaveAsync(string slot);
    Maybe<string> LastSlot();
}

public static class OwnTypes
{
    public static async Task<Result<int, Error>> Run(ISaveService saves)
    {
        saves.Save("a");                              // expect NOPE001
        await saves.SaveAsync("b");                   // expect NOPE001
        saves.SaveAsync("c");                         // expect NOPE001
        saves.LastSlot();                             // expect NOPE001

        _ = saves.Save("d");                          // explicit discard: allowed
        Result<int, Error> kept = saves.Save("e");    // used
        if (!kept.TryGetValue(out int bytes, out Error error)) return error;
        Console.WriteLine(bytes);                     // not a result
        return await saves.SaveAsync("f");            // returned
    }

    public static async Task Swallows(ISaveService saves)
    {
        try
        {
            _ = await saves.SaveAsync("a");
        }
        catch (Exception e)                           // expect NOPE002
        {
            Console.WriteLine(e.Message);
        }

        try
        {
            _ = await saves.SaveAsync("b");
        }
        catch (Exception e) when (!(e is OperationCanceledException))
        {
            Console.WriteLine(e.Message);
        }

        try
        {
            _ = await saves.SaveAsync("c");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
        }

        try
        {
            _ = saves.Save("d"); // no await in the try block
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
        }
    }
}
