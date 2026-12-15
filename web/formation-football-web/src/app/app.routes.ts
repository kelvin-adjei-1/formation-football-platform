import { Routes } from '@angular/router';
import { MatchCentre } from './app';
import { CompetitionCatalogPage, CompetitionDetailPage, SeasonDetailPage } from './competition-pages';
import { MatchDetailPage } from './match-detail';
import { PlayerDetailPage } from './player-detail';
import { TeamDetailPage } from './team-detail';
import { TeamDirectoryPage } from './team-directory';

export const routes: Routes = [
  { path: '', component: MatchCentre, pathMatch: 'full' },
  { path: 'competitions', component: CompetitionCatalogPage, pathMatch: 'full' },
  { path: 'competitions/:id', component: CompetitionDetailPage },
  { path: 'seasons/:id', component: SeasonDetailPage },
  { path: 'players/:id', component: PlayerDetailPage },
  { path: 'teams', component: TeamDirectoryPage, pathMatch: 'full' },
  { path: 'teams/:id', component: TeamDetailPage },
  { path: 'matches/:id', component: MatchDetailPage },
  { path: '**', redirectTo: '' },
];
