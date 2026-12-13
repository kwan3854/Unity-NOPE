# Maybe\<T\>使用指南

<sub>[← 指南](README.md) · [README](../../../../README-CN.md) · [English](../maybe.md) · [한국어](../ko/maybe.md) · [日本語](../ja/maybe.md) · **中文**</sub>

`Maybe<T>`表示一个可选值（类似于`Nullable<T>`但没有装箱和空检查的问题）。

```csharp
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 无值
```

## 1) 创建Maybe

```csharp
// 基本创建方法
Maybe<int> m1 = 100;         // => HasValue=true
Maybe<int> m2 = Maybe<int>.None; // => 无值

// 从可空类型创建
int? nullableInt = 10;
Maybe<int?> m3 = Maybe<int?>.From(nullableInt); // => HasValue=true
Assert.IsTrue(m3.HasValue);

nullableInt = null;
Maybe<int?> m4 = Maybe<int?>.From(nullableInt); // => 无值
Assert.IsFalse(m4.HasValue);
```

## 2) 核心Maybe方法

- **Map**: 如果有值则转换该值。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Map(x => $"值是 {x}");
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("值是 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Map(x => $"值是 {x}");
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Bind**: 将值转换为另一个`Maybe<T>`。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<string> m2 = m1.Bind(x => Maybe<string>.From($"值是 {x}"));
  
  Assert.IsTrue(m2.HasValue);
  Assert.AreEqual("值是 10", m2.Value);
  
  Maybe<int> m3 = Maybe<int>.None;
  Maybe<string> m4 = m3.Bind(x => Maybe<string>.From($"值是 {x}"));
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Tap**: 如果有值则执行副作用，不改变原值。
  ```csharp
  Maybe<int> m1 = 10;
  m1.Tap(x => Console.WriteLine($"值 = {x}"));
  
  Maybe<int> m2 = Maybe<int>.None;
  m2.Tap(x => Console.WriteLine($"值 = {x}")); // 不会输出任何内容
  ```

- **Match**: 将`Maybe<T>`转换为单一结果。
  ```csharp
  Maybe<int> m1 = 10;
  string result1 = m1.Match(
      onValue: val => $"值 = {val}",
      onNone: () => "无值"
  );
  
  Assert.AreEqual("值 = 10", result1);
  
  Maybe<int> m2 = Maybe<int>.None;
  string result2 = m2.Match(
      onValue: val => $"值 = {val}",
      onNone: () => "无值"
  );
  
  Assert.AreEqual("无值", result2);
  ```

- **Where**: 如果`HasValue`但不满足条件，则变为None。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> m2 = m1.Where(x => x > 5);
  
  Assert.IsTrue(m2.HasValue);
  
  Maybe<int> m3 = 3;
  Maybe<int> m4 = m3.Where(x => x > 5);
  
  Assert.IsFalse(m4.HasValue);
  ```

- **Execute**: 如果Maybe<T>有值则执行操作。
  ```csharp
    Maybe<int> m1 = 10;
    m1.Execute(val => Console.WriteLine($"将会打印: {val}"));
    Assert.AreEqual(10, m1.Value);
    
    Maybe<int> m2 = Maybe<int>.None;
    m2.Execute(val => Console.WriteLine($"不会打印: {val}"));
    Assert.IsFalse(m2.HasValue);
  ```

- **Or**: 如果无值则提供默认值。
  ```csharp
    Maybe<int> m1 = 10;
    Maybe<int> maybeValue1 = m1.Or(0);
  
    Assert.AreEqual(10, maybeValue1.Value);
  
    Maybe<int> m2 = Maybe<int>.None;
    var maybeValue2 = m2.Or(0);
  
    Assert.AreEqual(0, maybeValue2.Value);
  ```

- **GetValueOrThrow**, **GetValueOrDefault**: 直接提取值。
  ```csharp
  Maybe<int> m1 = 10;
  int value1 = m1.GetValueOrThrow(); // 有值，返回10
  
  Assert.AreEqual(10, value1);
  
  Maybe<int> m2 = Maybe<int>.None;
  int value2 = m2.GetValueOrDefault(0); // 无值，返回提供的默认值0
  
  Assert.AreEqual(0, value2);
  ```

- **OrElse**: 如果无值，通过函数提供备用的Maybe<T>。
  ```csharp
  Maybe<int> m1 = 10;
  Maybe<int> result1 = m1.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(10, result1.Value);  // 原始值
  
  Maybe<int> m2 = Maybe<int>.None;
  Maybe<int> result2 = m2.OrElse(() => Maybe<int>.From(100));
  
  Assert.AreEqual(100, result2.Value);  // 备用值
  
  // 当Maybe无值时也可以返回Result<T,E>
  Maybe<int> m3 = Maybe<int>.None;
  Result<int, string> result3 = m3.OrElse(() => 
      Result<int, string>.Failure("未找到值"));
  
  Assert.IsTrue(result3.IsFailure);
  ```

- **ToResult**: 将Maybe<T>转换为Result<T,E>，无值时使用提供的错误。
  ```csharp
  Maybe<int> m1 = 10;
  Result<int, string> result1 = m1.ToResult("无值");
  
  Assert.IsTrue(result1.IsSuccess);
  Assert.AreEqual(10, result1.Value);
  
  Maybe<int> m2 = Maybe<int>.None;
  Result<int, string> result2 = m2.ToResult("无值");
  
  Assert.IsTrue(result2.IsFailure);
  Assert.AreEqual("无值", result2.Error);
  ```

## 3) 集合辅助方法

我们提供返回`Maybe<T>`的**集合**辅助方法:

- `dict.TryFind(key) -> Maybe<TValue>`
  ```csharp
  Dictionary<string, int> dict = new() { { "apple", 10 }, { "banana", 5 } };
  Maybe<int> found = dict.TryFind("banana");
  
  Assert.IsTrue(found.HasValue);
  Assert.AreEqual(5, found.Value);
  
  Maybe<int> notFound = dict.TryFind("cherry");
  
  Assert.IsFalse(notFound.HasValue);
  ```

  `TryFind`接受`Dictionary<TKey, TValue>`、`IDictionary<TKey, TValue>`或`IReadOnlyDictionary<TKey, TValue>`。`Dictionary`直接查找，不经过接口。`SortedDictionary`、`ConcurrentDictionary`、`ReadOnlyDictionary`、`SortedList`以及同时实现这两个接口的自定义类型，仍像以前一样使用`IDictionary`重载。值为`null`的键返回`None`。**如果你的项目有自己的字典`TryFind`扩展方法（或使用CSharpFunctionalExtensions的），请阅读#103的CHANGELOG条目：** 与NOPE命名空间在同一层导入的`Dictionary`版本现在会产生歧义（CS0121）；只有当`using NOPE.Runtime.Core.Maybe;`位于比它更内层的作用域时，`IReadOnlyDictionary`版本才不再被调用：即你的扩展方法在文件顶部导入，而NOPE的`using`位于`namespace`块内（或文件范围`namespace`之后）。如果两个`using`位于同一层（包括都在`namespace`块内），仍然调用你自己的版本。CSharpFunctionalExtensions的`TryFind`返回它自己的`Maybe`，因此切换到NOPE版本的调用会返回NOPE的`Maybe<TValue>`，并且对`null`字典抛出`ArgumentNullException`而不是`NullReferenceException`。

- `source.TryFirst()`, `source.TryLast()` → Maybe<T>
  ```csharp
  List<int> list = new() { 1, 2, 3 };
  Maybe<int> first = list.TryFirst();
  
  Assert.IsTrue(first.HasValue);
  Assert.AreEqual(1, first.Value);
  
  Maybe<int> last = list.TryLast();
  
  Assert.IsTrue(last.HasValue);
  Assert.AreEqual(3, last.Value);
  
  List<int> emptyList = new();
  Maybe<int> none = emptyList.TryFirst();
  
  Assert.IsFalse(none.HasValue);
  ```

  数组、`List<T>`以及其他`IList<T>` / `IReadOnlyList<T>`按索引读取：`TryFirst()`和`TryLast()`不分配内存，`TryLast()`也不会遍历整个列表。传入谓词时，数组和`List<T>`同样不分配内存。第一个（或最后一个）元素为`null`时返回`None`，与空序列相同。

- `Choose(...)`从`Maybe<T>`序列中过滤出有值的项目。
  ```csharp
  List<Maybe<int>> list = new() { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
  List<int> chosen = list.Choose().ToList();
  
  Assert.AreEqual(2, chosen.Count);
  Assert.AreEqual(1, chosen[0]);
  Assert.AreEqual(3, chosen[1]);
  ```

## 4) LINQ集成

我们实现了`Select`, `SelectMany`, `Where`接口，因此你可以使用LINQ查询语法:
```csharp
Maybe<int> maybeNum = 50;
var query =
    from x in maybeNum
    where x > 10
    select x * 2;
// => Maybe(100)
```

## 5) Unity 对象存活检查（已销毁的对象）

在 Unity 中，已销毁的 `UnityEngine.Object` 仍然持有一个非 null 的 C# 包装引用（"假 null"）。为了 1.x 的向后兼容，`Maybe<T>.From(destroyedObject)` 和 `Maybe<T>` 的相等比较不会把已销毁的 Unity 对象当作 `None`。

持有 `UnityEngine.Object`（或运行时值可能是 `UnityEngine.Object` 的接口或 `object`）时，请使用可选的存活检查辅助方法：

- **`Maybe<T>.FromAlive(value)`**（位于 `NOPE.Runtime.Core.Maybe`）— 当 `value` 为 `null` 或已销毁的 `UnityEngine.Object` 时返回 `Maybe<T>.None`；否则返回 `Maybe<T>.From(value)`。
- **`maybe.WhereAlive()`**（位于可选命名空间 **`NOPE.Runtime.UnityKit`**）— 在调用时检查存活，如果 `maybe` 是 `None` 或其值已被销毁则返回 `Maybe<T>.None`，否则返回 `maybe`。还为可能在 `await` 边界期间被销毁的值提供了 `UniTask<Maybe<T>>`（`NOPE_UNITASK`）和 `Awaitable<Maybe<T>>`（`NOPE_AWAITABLE`）重载。
- **`maybe.TryGetAlive(out T value)`**（位于可选命名空间 **`NOPE.Runtime.UnityKit`**）— 在调用时检查存活；存活时返回 `true` 并输出 `value`，为 `None` 或已销毁时返回 `false`，且 `value = default`。

导入 `using NOPE.Runtime.UnityKit;` 即可使用 `WhereAlive` 和 `TryGetAlive`。把这些扩展放在 `NOPE.Runtime.UnityKit` 中，可以保证只导入 `NOPE.Runtime.Core.Maybe` 并使用项目自定义 `WhereAlive` / `TryGetAlive` 扩展的现有代码不会遇到 `CS0121` 或悄悄的重新绑定，也避免在 `NOPE.Runtime.*` 内部遮蔽根命名空间 `Unity.*`。

```csharp
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit; // 使用 WhereAlive 和 TryGetAlive 时导入

// Update / LateUpdate 中的守卫写法（TryGetAlive 不分配；每次调用都检查）:
private Maybe<Transform> _target;

void LateUpdate()
{
    if (_target.TryGetAlive(out var target))
        transform.LookAt(target);
}

// 创建与函数式链式调用:
Maybe<ITarget> enemy = Maybe<ITarget>.FromAlive(enemyBehaviour);
Vector3 pos = _target
    .WhereAlive()
    .Map(t => t.position)
    .GetValueOrDefault(Vector3.zero);

// 异步链（NOPE_UNITASK / NOPE_AWAITABLE）:
Maybe<Transform> live = await FindTargetAsync().WhereAlive();
```

注意:
- **主线程:** 持有 `UnityEngine.Object` 时，请在 Unity 主线程上调用 `FromAlive`、`WhereAlive` 和 `TryGetAlive`（与任何 `UnityEngine.Object` 访问一样）。在 Unity 编辑器中（在 6000.0 和 6000.3 上观察到），对于 `GameObject` 或 `Transform` 这类非脚本的已销毁对象，Unity 的 `== null` 检查在主线程之外会抛出 `InvalidOperationException`。异步的 `WhereAlive()` **不会**额外切换线程：它在 `await` 之后的代码恢复执行的地方检查存活。使用 UniTask 时，那是完成接收者的线程。使用 `Awaitable` 时，由 Unity 根据接收者决定：`AwaitableCompletionSource` 在完成它的线程上恢复，`async Awaitable` 方法在启动该方法的那类线程上恢复，所以在主线程上启动的方法无论在哪个线程上结束，都会在主线程上恢复。如果接收者可能在后台线程上恢复，请在调用 `WhereAlive()` 之前回到主线程。
- 存活状态在每次调用时检查，不做缓存，所以 `Object.Destroy(obj)` 之后的对象在当前帧内仍然存活，到下一帧才变为 `None`（而 `Object.DestroyImmediate(obj)` 会立即变为 `None`）。
- 适用于 `T : UnityEngine.Object`、接口和 `object`，且不会调用用户对 `Equals(null)` 的重写。
- `Maybe<T>.From` 和 `Maybe<T>` 的相等性（`==`、`Equals`、`GetHashCode`）保持不变；对 `FromAlive` 或 `WhereAlive` 返回的 `Maybe<T>`，相等性和哈希遵循存活状态（`maybe.WhereAlive() == Maybe<T>.None`）。
- 在 Unity 之外（`!UNITY_5_3_OR_NEWER`），所有非 null 的值都视为存活，核心保持不依赖引擎。如果你把 NOPE 的运行时源码放进 `"noEngineReferences": true` 的自定义 Unity `.asmdef` 中，请排除 `Maybe.Alive.cs`、`MaybeAliveExtensions.cs` 和 `SerializableMaybe.cs`，以及 Unity 适配器 `Runtime/Core/Unity/NopeJson.cs` 和 `NopeWebRequest*.cs`（或删除 `com.unity.modules.unitywebrequest` 和 `com.unity.modules.jsonserialize` 的 `versionDefines`），因为只要这些模块存在，适配器就会使用 `UnityEngine`。

## 6) Inspector 字段：`SerializableMaybe<T>`

Unity 不会序列化 `Maybe<T>`。对于在 Inspector 中设置的可选字段（例如覆盖值或目标），请使用 `SerializableMaybe<T>`（位于 **`NOPE.Runtime.UnityKit`**），并在代码读取它的地方调用 `ToMaybe()`：

```csharp
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;

public sealed class Turret : MonoBehaviour
{
    [SerializeField] private SerializableMaybe<float> _rangeOverride; // 开关关闭：默认射程
    [SerializeField] private SerializableMaybe<Transform> _target;    // 开关打开但未赋值：None
    [SerializeField] private List<SerializableMaybe<int>> _ammoPerWave;

    private float Range => _rangeOverride.ToMaybe().GetValueOrDefault(10f);

    private void Update()
    {
        if (_target.ToMaybe().TryGetValue(out var target))
            transform.LookAt(target);
    }
}
```

- Inspector 显示一个开关和值；开关关闭时，值处于禁用状态。绘制器位于包的 Editor 程序集中（支持 UI Toolkit 和 IMGUI Inspector），不会进入播放器。
- 开关关闭时 `ToMaybe()` 为 `None`，否则为 `Maybe<T>.FromAlive(value)`：`null` 值，以及未赋值、丢失（missing）或已销毁的 `UnityEngine.Object` 都是 `None`。它不分配内存。对于 Unity 对象，请像 `FromAlive` 一样在主线程调用。
- Unity 会把它保存在场景、预制体和 ScriptableObject 中，可以单独使用，也可以放在 `List<T>` 里；`T` 可以是 Unity 能序列化的任何类型：`int`、`string`、枚举、`UnityEngine.Object` 引用、`[Serializable]` 结构体和类。
- 开关关闭时 Unity 仍保留值，所以重新打开开关会恢复它。即使 Unity 会在值字段中为 `string` 填入 `""` 或为 `[Serializable]` 类创建默认实例，决定有无值的是开关（`_hasValue`），因此 `None` 经过序列化往返后仍是 `None`；在 Inspector 中打开开关后，`ToMaybe()` 会返回该值。
- 在代码中：使用 `new SerializableMaybe<int>(5)`，`new SerializableMaybe<T>(null)` 会得到 `None`（开关关闭，与 `Maybe<T>.From(null)` 一致），`SerializableMaybe<int>.None` 与 `default` 相同。`SerializableMaybe<T>` 不重写值相等性，请通过 `ToMaybe()` 进行比较。
