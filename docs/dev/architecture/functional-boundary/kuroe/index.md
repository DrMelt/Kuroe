# Kuroe

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Application["Application<br>Kuroe/Application"]
    Engine["Engine<br>Kuroe/Engine"]
    Entry["Entry<br>Kuroe/Entry"]
    Presentation["Presentation<br>Kuroe/Presentation"]
    Transport["Transport<br>Kuroe/Transport"]

    Application --> Engine
    Entry --> Application
    Entry --> Engine
    Entry --> Presentation
    Entry --> Transport
    Presentation --> Application
    Presentation --> Transport
    Transport --> Application
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Application |  | [Application](application/index.md) |
| Engine |  | [Engine](engine/index.md) |
| Entry |  | [Entry](entry/index.md) |
| Presentation |  | [Presentation](presentation/index.md) |
| Transport |  | [Transport](transport/index.md) |
