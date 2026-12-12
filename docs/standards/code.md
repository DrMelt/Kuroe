# 代码规范

- 使用当前版本的 .NET 最佳实践，不使用过时写法。
- 禁止使用 null 包容运算符抑制可空警告。
- 名称表达职责，遵循 Intention-Revealing Names：data、info、manager、helper 这类不承载职责的泛称是职责不清的症状。
- 逻辑归属由职责决定，遵循 Information Expert：被调用方的规则由其实现维护，调用方只保留自身业务决策。
- 对于 string、int 等基本类型，或者组合其他类型进行表达，如果它们表达新的语义，应当封装为类型对象。

## 格式规范

- `dotnet format --severity info` 通过。
