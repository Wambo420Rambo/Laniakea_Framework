// Code colours that follow JetBrains Rider's default schemes, so a type, a
// method, a field, a string and a number each read the way they do in the IDE.
// Dark follows "Rider Dark"; light follows "Rider Light" in spirit.

function scheme(c) {
  return {
    plain: {color: c.plain, backgroundColor: c.background},
    styles: [
      {types: ['comment', 'prolog', 'doctype', 'cdata'], style: {color: c.comment}},
      {types: ['preprocessor', 'directive'], style: {color: c.muted}},
      {types: ['punctuation', 'operator'], style: {color: c.plain}},
      {types: ['keyword', 'boolean', 'null', 'nil', 'important'], style: {color: c.keyword}},
      {types: ['class-name', 'builtin', 'type', 'namespace', 'tag'], style: {color: c.type}},
      {types: ['function', 'method'], style: {color: c.method}},
      {types: ['property', 'attr-name', 'variable', 'constant', 'parameter'], style: {color: c.field}},
      {types: ['string', 'char', 'attr-value', 'url', 'inserted'], style: {color: c.string}},
      {types: ['number'], style: {color: c.number}},
      {types: ['deleted'], style: {color: c.error}},
      // Keywords that are also types (bool, int, string, var) stay keyword blue.
      {types: ['keyword'], style: {color: c.keyword}},
    ],
  };
}

const dark = scheme({
  background: '#262626',
  plain: '#bdbdbd',
  muted: '#9b9b9b',
  keyword: '#6c95eb',
  type: '#c191ff',
  method: '#39cc9b',
  field: '#66c3cc',
  string: '#c9a26d',
  number: '#ed94c0',
  comment: '#85c46c',
  error: '#ff6b68',
});

const light = scheme({
  background: '#f7f7f8',
  plain: '#2b2b2b',
  muted: '#6b6b6b',
  keyword: '#0b49c7',
  type: '#8640c4',
  method: '#00775a',
  field: '#087a86',
  string: '#8c5300',
  number: '#b2306c',
  comment: '#3a7d2e',
  error: '#c4252b',
});

module.exports = {dark, light, scheme};
