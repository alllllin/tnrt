# 对serializedefaultsettings

# 已修

### 1. 自定义 `ContractResolver` 的重写方式有风险

`GetSerializableMembers` 没有调用 `base.GetSerializableMembers`，而是手动收集 `public instance` 的属性和字段。这会导致丢失 `DefaultContractResolver` 的内建过滤，至少有几个点：

- **索引器未过滤**  
  `objectType.GetProperties(...)` 会包含 `this[int]` 这类索引器属性，默认 `Json.NET` 会排除索引器。如果有被序列化类型包含索引器，序列化时可能报错或产生异常行为。

- **会漏掉带 `[JsonProperty]` 的私有成员**  
  当前只收集 `BindingFlags.Public | BindingFlags.Instance`。如果项目里有私有字段/属性标记了 `[JsonProperty]`，它们不会进入序列化成员列表。

- **继承隐藏成员可能重复**  
  如果基类和子类使用 `new` 隐藏同名成员，手动收集可能产生重复 JSON 键。

- **`Json.NET` 默认本身已支持 public 字段 + 属性**  
  在没有 `[JsonObject(MemberSerialization.OptIn)]` 等特殊特性的前提下，`Json.NET` 默认就会序列化 public properties 和 public fields。因此这个自定义 resolver 的核心目标可能与默认行为重复，反而替换掉了默认的完整成员发现流程。

建议：

- 如果只是想让 public 字段也能序列化，可以直接删掉 `FieldIncludeContractResolver`，使用默认 resolver。
- 如果确实需要自定义成员规则，建议先调用 base 再扩展，例如：

```csharp
protected override List<MemberInfo> GetSerializableMembers(Type objectType)
{
    var members = base.GetSerializableMembers(objectType);

    // 如有额外需要，再做过滤或追加
    // 注意避免加入索引器
    members.AddRange(objectType
        .GetFields(BindingFlags.Public | BindingFlags.Instance)
        .Where(f => !members.Exists(m => m.Name == f.Name)));

    return members;
}
```

不过实际场景中，如果只是“public 字段 + 属性”，建议不要自定义 resolver。

---

# 目前并不知道是否需要再多个线程进行初始化判断？

### 2. `_cachedSettings` 初始化非线程安全

当前是：

```csharp
if (_cachedSettings == null)
{
    _cachedSettings = CreateDefaultSettings();
}
```

在并发场景下，可能多个线程同时通过判断，创建多个配置实例。  
如果这个类只会在主线程初始化，问题不大；否则建议：

```csharp
private static readonly Lazy<JsonSerializerSettings> _cachedSettings =
    new Lazy<JsonSerializerSettings>(CreateDefaultSettings);

public static JsonSerializerSettings GetDefault()
{
    return _cachedSettings.Value;
}
```

---


### 3. 返回的是全局共享的可变实例

# 暂时保证调用方不会修改
`GetDefault()` 返回的是同一个 `JsonSerializerSettings` 实例。  
任何内部调用方如果修改它，会影响全局规则，例如：

```csharp
SerializeDefaultSettings.GetDefault().NullValueHandling = NullValueHandling.Include;
SerializeDefaultSettings.GetDefault().Converters.Add(...);
```

建议：

- 内部约定：返回的 settings 只读，不允许修改。
- 或者提供配置副本，内部保留基准配置。
- 如果 `SerializeHelper` 能保证调用方不会修改，那可以接受。

---

### 4. 文档描述与代码不一致

文档里提到“日期格式、字符串编码、类型名称处理等通用格式规则的统一定义”，但代码里没有这些配置。  
如果不是刻意省略，建议补上对应设置；如果暂时不配置，建议修正文档描述，避免后续维护误判。

---

### 5. 小提醒

- `NullValueHandling.Ignore` 会忽略值为 `null` 的字段。如果某些配置里 `null` 有语义，例如“清空字段”，需要权衡是否忽略。
- `Converters = new List<JsonConverter>()` 当前为空，后续如果要加转换器，最好在 `CreateDefaultSettings` 内集中添加，避免调用方修改全局实例。

整体结构清晰，职责收口在一个类里是好的；主要需要再确认自定义 resolver 是否真的需要，以及全局共享 settings 的只读约束。


# 关于SerializeHelper

---

### 1. 编译错误：`TryFromJson<T>` 默认参数写法不合法

```csharp
public static T TryFromJson<T>(string jsonStr, T defaultValue = default)
```

C# 中可选参数的默认值必须是编译时常量，`default` 对泛型 `T` 不是编译时常量，这段代码无法通过编译。

**建议改为重载或直接去掉默认值：**

```csharp
// 方案1：调用方显式传入默认值
public static T TryFromJson<T>(string jsonStr, T defaultValue)
{
    // ...
}

// 方案2：额外提供无默认值版本
public static T TryFromJson<T>(string jsonStr)
{
    return TryFromJson(jsonStr, default(T));
}
```

---

### 2. `SetDefaultSettings` 通过反射修改 `readonly` 静态字段，风险极高

当前实现：

```csharp
private static readonly JsonSerializerSettings DefaultSettings = SerializeDefaultSettings.GetDefault();

public static void SetDefaultSettings(JsonSerializerSettings settings)
{
    FieldInfo field = typeof(SerializeHelper).GetField(
        nameof(DefaultSettings), 
        BindingFlags.Static | BindingFlags.NonPublic);
    field?.SetValue(null, settings);
}
```

**问题：**

- **违反只读语义**：`readonly` 字段本应在初始化后不可变，反射破坏了这个约定。
- **运行时行为不确定**：在 .NET Core / .NET 5+ 中，反射修改静态 `readonly` 字段可能被 JIT 优化忽略，导致其他代码仍然读取旧值。
- **线程安全**：没有锁，并发调用或与正在进行的序列化并发时会产生数据竞争。
- **缓存不一致**：如果其他模块已经缓存了 `DefaultSettings` 的引用，修改不会影响它们。

**建议：** 将 `DefaultSettings` 改为可写属性，并提供初始化方法：

```csharp
private static JsonSerializerSettings _defaultSettings = SerializeDefaultSettings.GetDefault();

public static JsonSerializerSettings DefaultSettings
{
    get => _defaultSettings;
    set => _defaultSettings = value ?? throw new ArgumentNullException(nameof(value));
}

// 或者只暴露一个初始化方法，内部加锁
public static void SetDefaultSettings(JsonSerializerSettings settings)
{
    if (settings == null) throw new ArgumentNullException(nameof(settings));
    _defaultSettings = settings;
}
```

如果确实希望限制只能在启动阶段修改，可以增加一个标志位或使用 `Lazy<T>` 配合一次性初始化，但不要用反射。

---

### 3. 暴露 `JsonSerializerSettings` 类型破坏封装目标

类注释说“禁止各模块直接引用 Newtonsoft.Json”，但方法签名中公开了 `JsonSerializerSettings`：

```csharp
public static string ToJson(object obj, JsonSerializerSettings settings)
public static void SetDefaultSettings(JsonSerializerSettings settings)
```

调用方为了使用这些方法，必须引用 `Newtonsoft.Json` 程序集并了解其类型，这与“统一入口、屏蔽细节”的目标矛盾。

**建议：** 如果确实需要自定义序列化行为，可以提供更抽象的配置参数（如枚举、自定义配置类），或者文档明确说明仅限内部使用，不对外暴露。

---

### 4. `ToJson(object obj, JsonSerializerSettings settings)` 未处理 `settings` 为 null

传入 `null` 时，`JsonConvert.SerializeObject` 会使用 Json.NET 的全局默认设置，而不是 `SerializeDefaultSettings.GetDefault()`，这可能不符合调用者的预期。

**建议：** 若 `settings` 为 null，则回退到 `DefaultSettings`：

```csharp
public static string ToJson(object obj, JsonSerializerSettings settings)
{
    return JsonConvert.SerializeObject(obj, Formatting.None, settings ?? DefaultSettings);
}
```

---

### 5. `TryFromJson` 中捕获异常后记录日志可能泄露敏感内容

```csharp
LogUtils.Error($"[SerializeHelper] JSON反序列化失败: {ex.Message}\n原始内容: {jsonStr}");
```

将原始 JSON 字符串完整写入日志，如果 JSON 中包含用户敏感信息（密码、令牌、隐私数据），会造成泄露风险。

**建议：** 只记录异常信息和必要的上下文（如长度、来源），不要记录完整内容；或对日志内容进行脱敏。

---

### 6. `IsValidJson` 对“合法 JSON”的定义可能过宽

```csharp
JToken.Parse(jsonStr);
```

`JToken.Parse` 会把 `"123"`、`"true"`、`"null"`、`"\"hello\""` 等简单的 JSON 值也视为合法。如果你的需求是“合法 JSON 对象或数组”，则当前实现会返回 true 给这些简单值。

**建议：** 根据实际需求判断：如果只接受对象/数组，可以解析后检查 `JToken.Type` 是否为 `JTokenType.Object` 或 `JTokenType.Array`，或者使用 `JObject.Parse` / `JArray.Parse`。

---

### 7. `FromJson<T>` 对空字符串或 null 的行为需要明确

```csharp
public static T FromJson<T>(string jsonStr)
{
    return JsonConvert.DeserializeObject<T>(jsonStr, DefaultSettings);
}
```

- 如果 `jsonStr` 为 `null`，Newtonsoft.Json 会返回 `default(T)`（引用类型为 null，值类型为零值），不会抛异常。
- 如果 `jsonStr` 为空字符串 `""`，会抛出 `JsonReaderException`。

这可能导致调用方误以为空字符串会返回默认值。建议在方法内统一处理，比如空字符串返回 `default(T)` 或抛出更明确的异常。

---

### 8. `DeepClone<T>` 对值类型或包含循环引用的对象可能表现异常

- 如果 `T` 是值类型，`source == null` 判断恒为 false（因为装箱比较引用），但实际序列化反序列化仍能得到副本，影响不大。
- 如果对象包含循环引用，由于 `DefaultSettings` 中 `ReferenceLoopHandling = Error`，`DeepClone` 会抛出异常。这可能是预期的，但调用方未必知道。
- 如果对象包含不可序列化的成员（如 `IntPtr`、事件、委托等），也会失败。

**建议：** 在方法注释中明确限制，或捕获异常并给出更友好的错误信息。

---

### 9. `TryFromJson<T>(string jsonStr, out T result)` 与其他重载行为不一致

带 `out` 参数的版本捕获异常后不记录任何日志，而另一个版本会输出错误日志。如果项目希望统一错误处理，建议两个版本都记录日志，或者明确区分用途（例如 `out` 版本用于高频调用，避免日志刷屏）。

---

### 10. 默认配置实例的可变性未解决

`SerializeDefaultSettings.GetDefault()` 返回的是同一个缓存的 `JsonSerializerSettings` 实例。如果任何模块获取后修改（如添加转换器、修改属性），会污染全局配置。`SerializeHelper` 没有提供任何保护措施。

**建议：** 在 `SerializeDefaultSettings` 中返回副本，或在 `SerializeHelper` 中克隆一份作为实例字段，避免外部修改。

---

### 总结

最主要的问题是 **编译错误**（`TryFromJson` 默认参数）和 **反射修改 readonly 字段的可靠性/安全性**。其他问题多为架构封装和边界条件处理，建议根据实际使用场景权衡是否需要调整。