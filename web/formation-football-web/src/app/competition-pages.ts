import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { SiteFooter } from './site-footer';
import { TeamImage } from './team-image';
import { SkipLink } from './skip-link';

interface Competition {
  id: string;
  name: string;
  countryCode: string;
  type: string | null;
  isActive: boolean | null;
}

interface Season {
  id: string;
  competitionId: string;
  name: string;
  status: string;
  startDate: string;
  endDate: string;
}

interface Page<T> {
  items: T[];
  nextCursor: string | null;
}

interface CompetitionDetail extends Competition {
  seasonsUrl: string;
}

interface SeasonMatch {
  id: string;
  kickoffUtc: string | null;
  kickoffLocalDate: string | null;
  kickoffLocalTime: string | null;
  home: { id: string; name: string; countryCode: string | null };
  away: { id: string; name: string; countryCode: string | null };
  score: { home: number; away: number } | null;
}

interface SeasonOverview {
  season: Season;
  competition: Competition;
  stages: { name: string; matches: SeasonMatch[] }[];
}

@Component({
  selector: 'app-competition-catalog',
  imports: [RouterLink, SiteFooter, SkipLink],
  templateUrl: './competition-catalog.html',
  styleUrl: './competition-pages.css',
})
export class CompetitionCatalogPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private competitionsRequest?: Subscription;
  protected readonly competitions = signal<Competition[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal(false);
  protected readonly moreLoading = signal(false);
  protected readonly moreError = signal(false);

  ngOnInit(): void {
    this.loadCompetitions();
  }

  ngOnDestroy(): void {
    this.competitionsRequest?.unsubscribe();
  }

  protected loadCompetitions(cursor: string | null = null): void {
    this.competitionsRequest?.unsubscribe();
    if (cursor) {
      this.moreLoading.set(true);
      this.moreError.set(false);
    } else {
      this.loading.set(true);
      this.error.set(false);
      this.moreError.set(false);
      this.nextCursor.set(null);
      this.competitions.set([]);
    }

    let params = new HttpParams().set('pageSize', '20');
    if (cursor) params = params.set('cursor', cursor);
    this.competitionsRequest = this.http.get<Page<Competition>>('/api/v1/competitions', { params }).subscribe({
      next: page => {
        this.competitions.set(cursor ? [...this.competitions(), ...page.items] : page.items);
        this.nextCursor.set(page.nextCursor);
        this.loading.set(false);
        this.moreLoading.set(false);
      },
      error: () => {
        if (cursor) this.moreError.set(true);
        else this.error.set(true);
        this.loading.set(false);
        this.moreLoading.set(false);
      },
    });
  }

  protected loadMore(): void {
    const cursor = this.nextCursor();
    if (cursor && !this.moreLoading()) this.loadCompetitions(cursor);
  }
}

@Component({
  selector: 'app-competition-detail',
  imports: [RouterLink, SiteFooter, SkipLink],
  templateUrl: './competition-detail.html',
  styleUrl: './competition-pages.css',
})
export class CompetitionDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private competitionRequest?: Subscription;
  private seasonsRequest?: Subscription;
  private competitionId = '';
  protected readonly competition = signal<CompetitionDetail | null>(null);
  protected readonly seasons = signal<Season[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);
  protected readonly seasonsLoading = signal(false);
  protected readonly seasonsError = signal(false);
  protected readonly moreLoading = signal(false);
  protected readonly moreError = signal(false);

  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.competitionId = params.get('id') ?? '';
      this.loadCompetition();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.competitionRequest?.unsubscribe();
    this.seasonsRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadCompetition();
  }

  protected retrySeasons(): void {
    if (this.moreError()) this.loadMoreSeasons();
    else this.loadSeasons();
  }

  protected loadMoreSeasons(): void {
    const cursor = this.nextCursor();
    if (!cursor || this.moreLoading()) return;
    this.loadSeasons(cursor);
  }

  private loadCompetition(): void {
    this.competitionRequest?.unsubscribe();
    this.seasonsRequest?.unsubscribe();
    this.competition.set(null);
    this.seasons.set([]);
    this.nextCursor.set(null);
    this.error.set(null);
    this.seasonsError.set(false);
    this.moreError.set(false);
    this.loading.set(true);
    this.seasonsLoading.set(false);
    this.moreLoading.set(false);

    if (!this.competitionId) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }

    this.competitionRequest = this.http.get<CompetitionDetail>(
      `/api/v1/competitions/${this.competitionId}`,
    ).subscribe({
      next: competition => {
        this.competition.set(competition);
        this.loading.set(false);
        this.loadSeasons();
      },
      error: response => {
        this.error.set(response.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }

  private loadSeasons(cursor: string | null = null): void {
    this.seasonsRequest?.unsubscribe();
    if (cursor) {
      this.moreLoading.set(true);
      this.moreError.set(false);
    } else {
      this.seasonsLoading.set(true);
      this.seasonsError.set(false);
      this.moreError.set(false);
      this.nextCursor.set(null);
      this.seasons.set([]);
    }

    let params = new HttpParams()
      .set('pageSize', '20')
      .set('competitionId', this.competitionId);
    if (cursor) params = params.set('cursor', cursor);
    this.seasonsRequest = this.http.get<Page<Season>>('/api/v1/seasons', { params }).subscribe({
      next: page => {
        this.seasons.set(cursor ? [...this.seasons(), ...page.items] : page.items);
        this.nextCursor.set(page.nextCursor);
        this.seasonsLoading.set(false);
        this.moreLoading.set(false);
      },
      error: () => {
        if (cursor) this.moreError.set(true);
        else this.seasonsError.set(true);
        this.seasonsLoading.set(false);
        this.moreLoading.set(false);
      },
    });
  }
}

@Component({
  selector: 'app-season-detail',
  imports: [RouterLink, TeamImage, SiteFooter, SkipLink],
  templateUrl: './season-detail.html',
  styleUrl: './competition-pages.css',
})
export class SeasonDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private request?: Subscription;
  private id = '';
  protected readonly season = signal<SeasonOverview | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);

  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.id = params.get('id') ?? '';
      this.retry();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.request?.unsubscribe();
  }

  protected retry(): void {
    this.request?.unsubscribe();
    this.season.set(null);
    this.error.set(null);
    if (!this.id) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }
    this.loading.set(true);
    this.request = this.http.get<SeasonOverview>(`/api/v1/seasons/${this.id}`).subscribe({
      next: season => { this.season.set(season); this.loading.set(false); },
      error: response => {
        this.error.set(response.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
