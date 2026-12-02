import { Routes } from '@angular/router';
import { GameScreen } from './game/game-screen';
import { StartScreen } from './start/start-screen';

export const routes: Routes = [
  { path: '', component: StartScreen },
  { path: 'game/:id', component: GameScreen },
];
