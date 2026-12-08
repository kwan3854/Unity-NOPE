## FAILED: Unity 6000.0.85f2 player, Mono player

- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
- Variant: NOPE + CFE + NOPE Awaitable backend
- While running: 1. Sync purchase pipeline, enum error / mixed 70/30 / CFE 3.7.0, capturing lambdas

```
ConfigurationErrorsException: Type 'System.Transactions.Configuration.TransactionsSectionGroup, System.Transactions, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089, Custom=null' not found.
System.Configuration.InternalConfigurationHost.GetConfigType (System.String typeName, System.Boolean throwOnError) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.ConfigInfo.CreateInstance () (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.Configuration.GetSectionGroupInstance (System.Configuration.SectionGroupInfo group) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.ConfigurationSectionGroupCollection.get_Item (System.String name) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.Configuration.GetSection (System.String sectionName) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.ClientConfigurationSystem.System.Configuration.Internal.IInternalConfigSystem.GetSection (System.String configKey) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Configuration.ConfigurationManager.GetSection (System.String sectionName) (at <76069dbb861f4a7f8d998dfe397f7018>:0)
System.Transactions.TransactionManager..cctor () (at <137fc1f9ce7144fb996525187d4edfde>:0)
Rethrow as TypeInitializationException: The type initializer for 'System.Transactions.TransactionManager' threw an exception.
CSharpFunctionalExtensions.ResultExtensions..cctor () (at <321a82e42c004d49840961804bdb7429>:0)
Rethrow as TypeInitializationException: The type initializer for 'CSharpFunctionalExtensions.ResultExtensions' threw an exception.
PositioningBench.CfeScenarios.Purchase_Closure (PositioningBench.World w, System.Int32 id) (at unity/work/both/Assets/Bench/CfeScenarios.cs:30)
PositioningBench.BenchList+<>c.<Create>b__2_3 (PositioningBench.World w, System.Int32 id) (at unity/work/both/Assets/Bench/BenchList.cs:57)
PositioningBench.BenchList+<>c__DisplayClass0_0.<Mixed>b__0 (System.Int32 n) (at unity/work/both/Assets/Bench/BenchList.cs:18)
PositioningBench.PlayerRunner+<RunAll>d__14.MoveNext () (at unity/work/both/Assets/Bench/PlayerRunner.cs:116)
UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) (at ~/build/output/unity/unity/Runtime/Export/Scripting/Coroutines.cs:17)
```
