// Mermaid's flowchart tooltips call selection.transition(), which only exists
// once d3-transition has patched d3-selection. With d3 7.9.x the bundler can
// drop that side-effect import, so hovering a diagram node threw
// "tooltipElem.transition is not a function". Importing it here keeps it.
import 'd3-transition';
