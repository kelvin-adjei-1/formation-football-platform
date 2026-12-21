import { DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, OnDestroy, OnInit, computed, inject, input, signal } from '@angular/core';
import { Subscription } from 'rxjs';

interface SourceEvent {
  id?: string;
  period?: number;
  minute?: number;
  type?: { name?: string };
  team?: { id?: number; name?: string };
  player?: { name?: string };
  location?: number[];
  shot?: { outcome?: { name?: string }; statsbomb_xg?: number };
  pass?: { outcome?: { name?: string } };
}

interface TeamInsights {
  id: number;
  name: string;
  shots: SourceEvent[];
  passes: number;
  completedPasses: number | null;
  onTarget: number | null;
  xg: number | null;
}

@Component({
  selector: 'app-match-insights',
  imports: [DecimalPipe],
  templateUrl: './match-insights.html',
  styleUrl: './match-insights.css',
})
export class MatchInsights implements OnInit, OnDestroy {
  readonly matchId = input.required<string>();
  private readonly http = inject(HttpClient);
  private request?: Subscription;
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly events = signal<SourceEvent[]>([]);
  protected readonly selectedTeam = signal<number | null>(null);

  protected readonly teams = computed<TeamInsights[]>(() => {
    const teams = new Map<number, TeamInsights>();
    for (const event of this.events()) {
      if (event.period === 5 || typeof event.team?.id !== 'number' || !event.team.name) continue;
      const id = event.team.id;
      let team = teams.get(id);
      if (!team) {
        team = { id, name: event.team.name, shots: [], passes: 0, completedPasses: 0, onTarget: 0, xg: 0 };
        teams.set(id, team);
      }
      if (event.type?.name === 'Shot') {
        team.shots.push(event);
        const outcome = event.shot?.outcome?.name;
        if (!outcome) {
          team.onTarget = null;
        } else if (team.onTarget !== null && ['Goal', 'Saved', 'Saved to Post'].includes(outcome)) {
          team.onTarget++;
        }
        const xg = event.shot?.statsbomb_xg;
        if (typeof xg !== 'number' || !Number.isFinite(xg) || xg < 0 || xg > 1) {
          team.xg = null;
        } else if (team.xg !== null) {
          team.xg += xg;
        }
      } else if (event.type?.name === 'Pass') {
        team.passes++;
        if (!event.pass) {
          team.completedPasses = null;
        } else if (!event.pass.outcome && team.completedPasses !== null) {
          team.completedPasses++;
        }
      }
    }
    return [...teams.values()];
  });
  protected readonly shots = computed(() => this.teams()
    .filter(team => this.selectedTeam() === null || team.id === this.selectedTeam())
    .flatMap(team => team.shots));
  protected readonly mappedShots = computed(() => this.shots().filter(shot => this.hasLocation(shot)));
  protected readonly omittedEvents = computed(() => this.events().filter(event =>
    event.period !== 5 && (event.type?.name === 'Shot' || event.type?.name === 'Pass') &&
    (typeof event.team?.id !== 'number' || !event.team.name)).length);
  protected readonly maxShots = computed(() => Math.max(1, ...this.teams().map(team => team.shots.length)));

  ngOnInit(): void {
    this.load();
  }

  ngOnDestroy(): void {
    this.request?.unsubscribe();
  }

  protected load(): void {
    this.request?.unsubscribe();
    this.state.set('loading');
    this.request = this.http.get<unknown>(`/api/v1/matches/${this.matchId()}/events`).subscribe({
      next: data => {
        if (!Array.isArray(data) || data.some(event => !event || typeof event !== 'object' || Array.isArray(event))) {
          this.state.set('error');
          return;
        }
        this.events.set(data as SourceEvent[]);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  protected hasLocation(event: SourceEvent): boolean {
    const location = event.location;
    return Array.isArray(location) && location.length >= 2 &&
      Number.isFinite(location[0]) && Number.isFinite(location[1]) &&
      location[0] >= 0 && location[0] <= 120 && location[1] >= 0 && location[1] <= 80;
  }

  protected shotLabel(shot: SourceEvent): string {
    const minute = typeof shot.minute === 'number' ? `${shot.minute}'` : 'Time unavailable';
    const outcome = shot.shot?.outcome?.name ?? 'Outcome unavailable';
    const xg = shot.shot?.statsbomb_xg;
    const chance = typeof xg === 'number' && Number.isFinite(xg) && xg >= 0 && xg <= 1
      ? `, ${xg.toFixed(2)} xG` : '';
    return `${minute} · ${shot.player?.name ?? 'Unknown player'} · ${shot.team?.name ?? 'Unknown team'} · ${outcome}${chance}`;
  }
}
