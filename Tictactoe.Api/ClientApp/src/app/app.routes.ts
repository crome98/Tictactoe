import { Routes } from '@angular/router';
import { GamePlaceholder } from './game/game-placeholder';
import { StartScreen } from './start/start-screen';

export const routes: Routes = [
  { path: '', component: StartScreen },
  { path: 'game/:id', component: GamePlaceholder },
];
