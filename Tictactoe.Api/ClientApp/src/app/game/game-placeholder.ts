import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { map } from 'rxjs';

/** Stands in for the game screen until the playing slice replaces it (StartScreen.md SS-8). */
@Component({
  selector: 'app-game-placeholder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './game-placeholder.html',
  styleUrl: './game-placeholder.css',
})
export class GamePlaceholder {
  protected readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((params) => params.get('id') ?? '')), {
    initialValue: '',
  });
}
