let openDialogs = 0;
let previousOverflow = '';

export function modal(node: HTMLDialogElement) {
  const previousFocus = document.activeElement as HTMLElement | null;
  if (openDialogs++ === 0) {
    previousOverflow = document.documentElement.style.overflow;
    document.documentElement.style.overflow = 'hidden';
  }
  node.showModal();
  function trapFocus(event: KeyboardEvent) {
    if (event.key !== 'Tab' || event.defaultPrevented || event.metaKey || event.ctrlKey) return;
    // macOS WebKit can skip every button and leave the dialog from an interior field.
    const controls = [...node.querySelectorAll<HTMLElement>('button, input, select, textarea, a[href], summary, [tabindex]')]
      .filter(element => element.tabIndex >= 0 && !element.matches(':disabled') && !element.closest('[inert]')
        && element.getClientRects().length > 0 && getComputedStyle(element).visibility === 'visible');
    event.preventDefault();
    if (!controls.length) return;
    const current = controls.findIndex(element => element === document.activeElement);
    const next = event.shiftKey ? (current <= 0 ? controls.length - 1 : current - 1) : (current + 1) % controls.length;
    controls[next].focus();
  }
  node.addEventListener('keydown', trapFocus);
  return {
    destroy() {
      node.removeEventListener('keydown', trapFocus);
      node.close();
      if (--openDialogs === 0) document.documentElement.style.overflow = previousOverflow;
      if (previousFocus?.isConnected) previousFocus.focus({ preventScroll: true });
    },
  };
}
