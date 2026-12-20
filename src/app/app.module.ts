import { NgModule, isDevMode } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';
import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { provideHttpClient, withInterceptorsFromDi, withXhr } from '@angular/common/http';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { ServiceWorkerModule } from '@angular/service-worker';
import { TimeagoModule } from 'ngx-timeago';
import { DashboardPageComponent } from "../pages/dashboard-page/dashboard-page.component";
import {SteamApiService} from "../services/steam-api/steam-api.service";
import {UptimeKumaService} from "../services/uptime-kuma/uptime-kuma.service";
import {ActivityService} from "../services/activity/activity.service";

@NgModule({
    declarations: [
        AppComponent,
        DashboardPageComponent,
    ],
    bootstrap: [AppComponent],
    imports: [
        BrowserModule,
        AppRoutingModule,
        ReactiveFormsModule,
        FormsModule,
        ServiceWorkerModule.register('ngsw-worker.js', {
            enabled: !isDevMode(),
            registrationStrategy: 'registerWhenStable:30000'
        }),
        TimeagoModule.forRoot(),
    ], providers: [
        provideHttpClient(withXhr(), withInterceptorsFromDi()),
        SteamApiService,
        UptimeKumaService,
        ActivityService
    ]
})
export class AppModule {
}
