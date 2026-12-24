import { Component, ElementRef, afterNextRender, output, viewChild } from '@angular/core';

@Component({
  selector: 'app-modal',
  template: `<dialog #dialog aria-modal="true" (close)="closed.emit()"><ng-content /></dialog>`,
})
export class Modal {
  readonly closed = output();
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    afterNextRender(() => this.dialog().nativeElement.showModal());
  }
}
