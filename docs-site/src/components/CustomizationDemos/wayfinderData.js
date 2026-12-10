// The values of the live Wayfinder menu, from the C# files named above each part.

// WayfinderSettings.cs and its three pages.
export const defaults = {
  interactionRange: 3, holdInteraction: true, interactionHints: true,
  enableAutoPickup: false, commonMaterials: true, rareMaterials: false, questItems: true,
  cameraDistance: 5, cameraShake: 35, reduceCameraShake: false,
  showCompass: true, showObjectiveMarker: true, showGatheringNodes: true, mapMarkerRange: 500,
  hudScale: 100, hudOpacity: 90, showStaminaBar: true, showInteractionPrompt: true,
  openMap: 'M', openMapMode: 'Toggle', toggleHud: 'H', toggleHudMode: 'Toggle', showObjective: 'J', showObjectiveMode: 'Hold',
  holdToSprint: true, invertCameraY: false, mouseSensitivity: 5,
  highContrast: false, reduceMotion: false,
};

const toggle = (label, key, off) => ({kind: 'toggle', label, key, off});
const slider = (label, key, min, max, suffix = '', step = 1, off = undefined) => ({kind: 'slider', label, key, min, max, suffix, step, off});
const bind = (label, key) => ({kind: 'bind', label, key});
const pickupOff = (v) => !v.enableAutoPickup;

// The attribute pages: {title, icon, column, rows}. `off` is EnableIf, the other way round.
export const sections = {
  Gameplay: [
    {title: 'Interaction', icon: 'Aim', column: 0, rows: [slider('Interaction range', 'interactionRange', 1, 5, ' m'), toggle('Hold interaction', 'holdInteraction'), toggle('Interaction hints', 'interactionHints')]},
    {title: 'Auto-pickup', icon: 'Layers', column: 0, rows: [toggle('Enable auto-pickup', 'enableAutoPickup'), toggle('Common materials', 'commonMaterials', pickupOff), toggle('Rare materials', 'rareMaterials', pickupOff), toggle('Quest items', 'questItems', pickupOff)]},
    {title: 'Camera', icon: 'Eye', column: 1, rows: [slider('Camera distance', 'cameraDistance', 2, 8, ' m'), slider('Camera shake', 'cameraShake', 0, 100, '%', 1, (v) => v.reduceCameraShake), toggle('Reduce camera shake', 'reduceCameraShake')]},
  ],
  'World & HUD': [
    {title: 'World display', icon: 'Globe', column: 0, rows: [toggle('Show compass', 'showCompass'), toggle('Show objective marker', 'showObjectiveMarker'), toggle('Show gathering nodes', 'showGatheringNodes'), slider('Map marker range', 'mapMarkerRange', 100, 1000, ' m', 50, (v) => !v.showGatheringNodes)]},
    {title: 'HUD', icon: 'Monitor', column: 0, rows: [slider('HUD scale', 'hudScale', 75, 125, '%'), slider('HUD opacity', 'hudOpacity', 20, 100, '%'), toggle('Show stamina bar', 'showStaminaBar'), toggle('Show interaction prompt', 'showInteractionPrompt')]},
  ],
  Controls: [
    {title: 'Keys', icon: 'Bolt', column: 0, rows: [bind('Open map', 'openMap'), bind('Toggle HUD', 'toggleHud'), bind('Show objective', 'showObjective')]},
    {title: 'Movement and camera', icon: 'Move', column: 0, rows: [toggle('Hold to sprint', 'holdToSprint'), toggle('Invert camera Y', 'invertCameraY'), slider('Mouse sensitivity', 'mouseSensitivity', 1, 10)]},
  ],
};

// Help texts: every setting but these is only for a real mod to read.
const usedHere = ['showCompass', 'showObjectiveMarker', 'hudScale', 'hudOpacity', 'showStaminaBar'];
export const helpFor = (key) =>
  key === 'reduceCameraShake'
    ? 'Sample setting: while it is on, a real mod would ignore Camera shake.'
    : usedHere.includes(key)
      ? undefined
      : 'Sample setting: a real mod would read this value.';

// Profile.cs
export const profiles = [
  {
    name: 'Explorer',
    lines: ['All world displays on, auto-pickup off', 'HUD scale 100%, HUD opacity 90%'],
    values: {showCompass: true, showObjectiveMarker: true, showGatheringNodes: true, enableAutoPickup: false, hudScale: 100, hudOpacity: 90},
  },
  {
    name: 'Minimal HUD',
    lines: ['Compass on, objective marker off,', 'gathering nodes off', 'HUD scale 90%, HUD opacity 65%'],
    values: {showCompass: true, showObjectiveMarker: false, showGatheringNodes: false, hudScale: 90, hudOpacity: 65},
  },
  {
    name: 'Accessibility',
    lines: ['High contrast on, reduce motion on', 'HUD scale 115%, HUD opacity 100%'],
    values: {highContrast: true, reduceMotion: true, hudScale: 115, hudOpacity: 100},
  },
];
export const activeProfile = (v) => profiles.find((p) => Object.entries(p.values).every(([key, value]) => v[key] === value))?.name ?? 'Custom';

// ActivityLog.cs
export const categories = ['Common material', 'Rare material', 'Quest item'];
export const firstRows = [
  ['Iron Ore', 'Common material', 3, '00:41:52'],
  ['Moonleaf', 'Rare material', 1, '00:40:18'],
  ['Oak Resin', 'Common material', 2, '00:38:44'],
  ['Ancient Seal', 'Quest item', 1, '00:35:10'],
  ['Iron Ore', 'Common material', 2, '00:31:06'],
];
export const samplePickup = ['Iron Ore', 'Common material', 1, '00:42:30'];

// AboutPage.cs
export const features = [['Sliders', 'Generated settings'], ['Picture', 'Custom page composition'], ['Monitor', 'Panels'], ['Layers', 'Table'], ['Bolt', 'Graph'], ['User', 'Configs/profiles']];
