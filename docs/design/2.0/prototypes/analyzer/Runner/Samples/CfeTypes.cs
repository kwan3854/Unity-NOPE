// Sample analysed by the runner: the same mistakes with CSharpFunctionalExtensions' types.
using System;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;

public interface ICfeSaveService
{
    Result<int, string> Save(string slot);
    Result SaveLegacy(string slot);
    UnitResult<string> Delete(string slot);
    Task<Result<int>> SaveAsync(string slot);
    Maybe<string> LastSlot();
}

public static class CfeTypes
{
    public static async Task<Result<int>> Run(ICfeSaveService saves)
    {
        saves.Save("a");                              // expect NOPE001
        saves.SaveLegacy("a");                        // expect NOPE001
        saves.Delete("a");                            // expect NOPE001
        await saves.SaveAsync("b");                   // expect NOPE001
        saves.LastSlot();                             // expect NOPE001
        saves.Save("c").Tap(v => Console.WriteLine(v)); // expect NOPE001

        _ = saves.Save("d");
        return await saves.SaveAsync("e");
    }

    public static async Task Swallows(ICfeSaveService saves)
    {
        try
        {
            _ = await saves.SaveAsync("a");
        }
        catch                                         // expect NOPE002
        {
            Console.WriteLine("failed");
        }
    }
}
