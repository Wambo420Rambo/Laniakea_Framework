// Extra C# tokens so code reads like JetBrains Rider: Prism's grammar leaves
// member access, field names and named attribute arguments as plain text.

const early = () => ({
  // A type before a member access: Key.F1, LaniakeaMenu.Notify, NoticeKind.Error.
  'type-ref': {pattern: /(?<![.\w])[A-Z]\w*(?=\s*\.)/, alias: 'class-name'},
  // A member after a dot that is not called: Key.F1, menu.Panels, radar.ShowsWhenClosed.
  member: {pattern: /(?<=\.\s*)[A-Za-z_]\w*\b(?!\s*[(<])/, alias: 'property'},
  // A field being declared or a named argument being set: Esp = true, Label = "…".
  'field-name': {pattern: /\b[A-Z]\w*(?=\s*=(?![=>]))/, alias: 'property'},
});

const late = () => ({
  // Remaining PascalCase names, such as enum members in a declaration.
  'pascal-name': {pattern: /\b[A-Z]\w*\b/, alias: 'property'},
});

const done = new WeakSet();

// Rebuild the grammar in place (same object, so nested references stay valid),
// putting the early tokens before 'operator'.
function patch(grammar) {
  if (!grammar || done.has(grammar)) return;
  const entries = Object.entries(grammar);
  for (const [key] of entries) delete grammar[key];
  for (const [key, value] of entries) {
    if (key === 'operator') Object.assign(grammar, early());
    grammar[key] = value;
  }
  Object.assign(grammar, late());
  done.add(grammar);
}

function extendCsharp(Prism) {
  const cs = Prism.languages.csharp;
  if (!cs) return;
  patch(cs);
  const args = cs.attribute && cs.attribute.inside && cs.attribute.inside['attribute-arguments'];
  if (args && args.inside) patch(args.inside);
}

module.exports = extendCsharp;
