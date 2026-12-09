// cppreference-style syntax boxes: one numbered row per form, tokens in boxes,
// placeholders in grey italics, optional parts marked in green.
import React from 'react';
import clsx from 'clsx';
import styles from './Syntax.module.css';

/** The table. Put <SyntaxRow> elements inside. */
export function Syntax({children, title}) {
  return (
    <div className={styles.syntax}>
      {title && <div className={styles.title}>{title}</div>}
      <table className={styles.table}>
        <tbody>{children}</tbody>
      </table>
    </div>
  );
}

/** One form: n is the number shown on the right, since/note go in the last column. */
export function SyntaxRow({n, since, note, children}) {
  return (
    <tr className={styles.row}>
      <td className={styles.form}>{children}</td>
      <td className={styles.number}>{n != null ? `(${n})` : ''}</td>
      <td className={styles.since}>{since ? `(since ${since})` : note ? <span className={styles.note}>{note}</span> : ''}</td>
    </tr>
  );
}

/** Literal code the user types: a keyword, attribute name or punctuation. */
export function K({children}) {
  return <code className={styles.k}>{children}</code>;
}

/** A placeholder the user fills in. Add opt for "(optional)". */
export function P({children, opt}) {
  return (
    <span className={styles.p}>
      {children}
      {opt && <span className={styles.opt}>(optional)</span>}
    </span>
  );
}

/** The list under the table that explains each placeholder. */
export function SyntaxDefs({children}) {
  return <dl className={styles.defs}>{children}</dl>;
}

export function Def({name, children}) {
  return (
    <>
      <dt className={clsx(styles.p, styles.defName)}>{name}</dt>
      <dd className={styles.defText}>{children}</dd>
    </>
  );
}
