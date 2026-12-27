import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import {DashboardPageComponent} from "../pages/dashboard-page/dashboard-page.component";
import {YearReviewPageComponent} from "../pages/year-review-page/year-review-page.component";
import {RecentGamesPageComponent} from "../pages/recent-games-page/recent-games-page.component";

const routes: Routes = [
    {
        path: 'welcome',
        component: DashboardPageComponent
    },
    {
        path: 'year-in-review',
        component: YearReviewPageComponent
    },
    {
        path: 'year-in-review/:year',
        component: YearReviewPageComponent
    },
    {
        path: 'activity/:platform',
        component: RecentGamesPageComponent
    },
    { path: '**', pathMatch: 'full', redirectTo: 'welcome' }
];

@NgModule({
    imports: [
        RouterModule.forRoot(routes, { useHash: true })
    ],
    exports: [
        RouterModule
    ]
})
export class AppRoutingModule {
}
