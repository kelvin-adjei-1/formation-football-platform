import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { TeamImage } from './team-image';
import { SiteFooter } from './site-footer';

interface TeamDetail {
  id: string;
  name: string;
  shortName: string | null;
  countryCode: string | null;
}

@Component({
  selector: 'app-team-detail',
  imports: [RouterLink, TeamImage, SiteFooter],
  templateUrl: './team-detail.html',
  styleUrl: './team-detail.css',
})
export class TeamDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private teamRequest?: Subscription;
  private teamId = '';
  protected readonly team = signal<TeamDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);
  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.teamId = params.get('id') ?? '';
      this.loadTeam();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.teamRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadTeam();
  }

  private loadTeam(): void {
    this.teamRequest?.unsubscribe();
    this.team.set(null);
    this.error.set(null);
    if (!this.teamId) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }

    this.loading.set(true);
    this.teamRequest = this.http.get<TeamDetail>(`/api/v1/teams/${this.teamId}`).subscribe({
      next: team => {
        this.team.set(team);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
