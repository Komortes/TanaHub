// WebKit can leave focus on a newly disabled button until after Svelte's tick.
// Other browsers move it to the body. Respect a later choice in either case.
export function restoreActionFocus(
  trigger: Element | null, fallback: HTMLElement | null | undefined, options: FocusOptions = { preventScroll: true },
) {
  if (!(trigger instanceof HTMLElement) || trigger === document.body
    || (document.activeElement !== document.body && document.activeElement !== trigger)) return;
  const target = trigger.isConnected && !trigger.matches(':disabled') ? trigger : fallback;
  if (target?.isConnected && !target.closest('[hidden], [inert]')) target.focus(options);
}
