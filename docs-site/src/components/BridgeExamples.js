import React from 'react';
import CodeBlock from '@theme/CodeBlock';

const examples = [
  {
    "title": "A · Menu app (Program.cs)",
    "code": "using Laniakea;\n\nusing var menu = LaniakeaMenu.Create(new Settings());\nmenu.OpenBridge(\"Sample\");\nmenu.Run();\n\npublic sealed class Settings\n{\n    [Toggle(Label = \"Log test\")]\n    public bool LogTest = false;\n\n    [Slider(1, 3, Step = 1, Suffix = \"×\")]\n    public int Speed = 1;\n}"
  },
  {
    "title": "B · Game plugin (inside the BepInEx plugin class)",
    "code": "private LaniakeaLink _link = null!;\n\nprivate void Awake()\n{\n    _link = LaniakeaLink.Connect(\"Sample\");\n    _link.MenuConnected += ReportSettings;\n    _link.MenuLost += () => ReportValues(false, 1);\n    _link.Changed += (name, _) => ReportSetting(name);\n}\n\nprivate void Update() => _link.Poll();\nprivate void OnDestroy() => _link.Dispose();\n\nprivate void ReportSettings()\n{\n    ReportValues(_link.Get(\"LogTest\", false), _link.Get(\"Speed\", 1));\n}\n\nprivate void ReportValues(bool logTest, int speed)\n{\n    ReportLogTest(logTest);\n    ReportSpeed(speed);\n}\n\nprivate void ReportSetting(string name)\n{\n    if (name == \"LogTest\")\n        ReportLogTest(_link.Get(\"LogTest\", false));\n\n    if (name == \"Speed\")\n        ReportSpeed(_link.Get(\"Speed\", 1));\n}\n\nprivate void ReportLogTest(bool enabled) =>\n    Logger.LogInfo(enabled ? \"Log test: ON\" : \"Log test: OFF\");\n\nprivate void ReportSpeed(int speed) => Logger.LogInfo($\"Speed: {speed}x\");"
  }
];

export default function BridgeExamples() {
  return examples.map(({title, code}) => (
    <CodeBlock key={title} language="csharp" title={title}>
      {code}
    </CodeBlock>
  ));
}
