// The fullscreen view scales a copy of the page diagram. A native modal keeps
// keyboard focus inside it and handles Escape.
import React, {useEffect, useRef, useState} from 'react';
import Mermaid from '@theme-original/Mermaid';

export default function MermaidWithFullscreen(props) {
  const box = useRef(null);
  const trigger = useRef(null);
  const dialog = useRef(null);
  const [svg, setSvg] = useState(null);

  useEffect(() => {
    if (!svg) return undefined;
    const modal = dialog.current;
    const body = document.body;
    const previousOverflow = body.style.overflow;
    modal.showModal();
    body.style.overflow = 'hidden';
    return () => {
      if (modal.open) modal.close();
      body.style.overflow = previousOverflow;
    };
  }, [svg]);

  const open = () => {
    const el = box.current?.querySelector('.docusaurus-mermaid-container svg');
    if (el) setSvg(el.outerHTML);
  };
  const close = () => dialog.current.close();

  return (
    <div className="vd-diagram" ref={box}>
      <button ref={trigger} type="button" className="vd-diagram-button" onClick={open} aria-haspopup="dialog">
        <svg aria-hidden="true" viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" strokeWidth="1.6">
          <path d="M2 6V2h4M10 2h4v4M14 10v4h-4M6 14H2v-4" />
        </svg>
        Fullscreen
      </button>
      <Mermaid {...props} />
      {svg && (
        <dialog ref={dialog} className="vd-diagram-overlay" aria-label="Fullscreen diagram"
          onClose={() => {
            if (dialog.current?.open) return;
            setSvg(null);
            trigger.current?.focus();
          }}
          onClick={(event) => {
            if (event.target === event.currentTarget) close();
          }}>
          <button type="button" className="vd-diagram-close" autoFocus onClick={close} aria-label="Close fullscreen diagram">
            ✕
          </button>
          <div className="vd-diagram-full" dangerouslySetInnerHTML={{__html: svg}} />
        </dialog>
      )}
    </div>
  );
}
