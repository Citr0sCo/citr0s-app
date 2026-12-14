import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { map, Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import {
    IUptimeKumaHeartbeat,
    IUptimeKumaMonitor,
    IUptimeKumaStatus
} from './types/uptime-kuma-status.type';
import {
    IUptimeKumaHeartbeatResponse,
    IUptimeKumaMonitorResponse,
    IUptimeKumaStatusResponse
} from './types/uptime-kuma-status-response.type';

@Injectable()
export class UptimeKumaService {
    private readonly _httpClient: HttpClient = inject(HttpClient);

    public getStatus(): Observable<IUptimeKumaStatus> {
        return this._httpClient.get<IUptimeKumaStatusResponse>(`${environment.apiBaseUrl}/api/uptime-kuma/status`)
            .pipe(
                map((response: IUptimeKumaStatusResponse): IUptimeKumaStatus => ({
                    retrievedAt: response.RetrievedAt,
                    monitors: (response.Monitors ?? []).map((monitor: IUptimeKumaMonitorResponse): IUptimeKumaMonitor => ({
                        id: monitor.Id,
                        name: monitor.Name,
                        groupName: monitor.GroupName,
                        isUp: monitor.IsUp,
                        uptime24Hours: monitor.Uptime24Hours,
                        history: (monitor.History ?? []).map((heartbeat: IUptimeKumaHeartbeatResponse): IUptimeKumaHeartbeat => ({
                            status: heartbeat.Status,
                            time: heartbeat.Time,
                            ping: heartbeat.Ping,
                            message: heartbeat.Message
                        }))
                    }))
                }))
            );
    }
}
