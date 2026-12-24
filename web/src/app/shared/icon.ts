import { Component, computed, input } from '@angular/core';

const PATHS = {
  home: 'M4 11l8-7 8 7v9h-5v-6H9v6H4z',
  list: 'M4 7h16M4 12h16M4 17h16',
  alert: 'M12 4l9 16H3zM12 10v4M12 17v.5',
  upload: 'M12 4v11M7 10l5 5 5-5M4 20h16',
  chart: 'M5 20v-8M12 20V4M19 20v-11',
  sliders: 'M4 7h9M17 7h3M4 17h3M11 17h9M13 7a2 2 0 104 0a2 2 0 10-4 0M7 17a2 2 0 104 0a2 2 0 10-4 0',
  users: 'M5.5 8a3.5 3.5 0 107 0a3.5 3.5 0 10-7 0M3 20c0-4 3-6 6-6s6 2 6 6M16 5a3 3 0 010 6M18 14c2 1 3 3 3 6',
  clock: 'M4 12a8 8 0 1016 0a8 8 0 10-16 0M12 7v5l3 2',
  bell: 'M6 16V11a6 6 0 0112 0v5l2 2H4zM10 21h4',
  exit: 'M14 4H5v16h9M10 12h11M18 8l4 4-4 4',
};
export type IconName = keyof typeof PATHS;

@Component({
  selector: 'app-icon',
  template: `<svg class="ic" viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="d()" /></svg>`,
  styles: ':host { display: inline-flex; }',
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly d = computed(() => PATHS[this.name()]);
}
