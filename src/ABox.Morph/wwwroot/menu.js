// menu.js — MorphMenu's keyboard contract (the APG menu-button pattern's menu half).
//
// The native popover primitive supplies open/close, light dismiss, Escape (with focus returned
// to the invoker) and the invoker's expanded state — but it deliberately does NOT move focus
// into the popover or give role="menu" its arrow-key semantics. Those are exactly what a screen
// reader announces when it hears "menu", so shipping the role without them would make the widget
// read as broken. This module is that missing half:
//   • open  → focus the first item (Enter/Space/click on the trigger all land here);
//   • ArrowDown/ArrowUp/Home/End → move focus among the items;
//   • Tab   → close (focus returns to the invoker via the popover's own hide steps).
// Enter/Space activation, Escape and light dismiss stay native.

const ITEMS = '[role="menuitem"]:not([disabled])';

export function attach(menu) {
  const items = () => [...menu.querySelectorAll(ITEMS)];

  const onToggle = (e) => {
    if (e.newState === 'open') items()[0]?.focus();
  };

  const onKeydown = (e) => {
    if (e.key === 'Tab') {
      // APG: Tab closes the menu rather than leaving a top-layer surface stranded behind the
      // focus. The popover's hide steps restore focus to the invoker.
      e.preventDefault();
      menu.hidePopover();
      return;
    }

    const list = items();
    if (list.length === 0) return;
    const at = list.indexOf(document.activeElement);
    let to;
    if (e.key === 'ArrowDown') to = at < 0 ? 0 : (at + 1) % list.length;
    else if (e.key === 'ArrowUp') to = at < 0 ? list.length - 1 : (at - 1 + list.length) % list.length;
    else if (e.key === 'Home') to = 0;
    else if (e.key === 'End') to = list.length - 1;
    else return;
    e.preventDefault();
    list[to].focus();
  };

  menu.addEventListener('toggle', onToggle);
  menu.addEventListener('keydown', onKeydown);

  return {
    dispose() {
      menu.removeEventListener('toggle', onToggle);
      menu.removeEventListener('keydown', onKeydown);
    },
  };
}
