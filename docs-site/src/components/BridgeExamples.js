import React from 'react';
import CodeBlock from '@theme/CodeBlock';

const examples = [
  {
    "title": "A · Menu app (Program.cs)",
    "code": "using Laniakea;\n\nusing var menu = LaniakeaMenu.Create(new Settings());\nmenu.OpenBridge(\"MyGame\"); // opens the bridge\nmenu.Run();\n\npublic sealed class Settings\n{\n    [Toggle] public bool Immortality;\n\n    [Slider(1, 3, Suffix = \"×\")] public int Speed = 1;\n}"
  },
  {
    "title": "B · Game plugin (inside the BepInEx plugin class)",
    "code": "private LaniakeaLink _link = null!;\n\nprivate void Awake()\n{\n    _link = LaniakeaLink.Connect(\"MyGame\"); // joins the bridge the menu opened\n    _link.MenuConnected += () => Report(_link.Get(\"Immortality\", false), _link.Get(\"Speed\", 1));\n    _link.MenuLost += () => Report(false, 1);\n    _link.Changed += (name, value) => Logger.LogInfo($\"{name} = {value}\");\n}\n\nprivate void Update() => _link.Poll();\nprivate void OnDestroy() => _link.Dispose();\n\nprivate void Report(bool immortality, int speed) =>\n    Logger.LogInfo($\"Immortality: {immortality}, speed: {speed}x\");"
  }
];

export default function BridgeExamples() {
  return examples.map(({title, code}) => (
    <CodeBlock key={title} language="csharp" title={title}>
      {code}
    </CodeBlock>
  ));
}
