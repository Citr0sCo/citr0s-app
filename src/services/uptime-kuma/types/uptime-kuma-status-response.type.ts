/** Payload shapes returned by the backend's /api/uptime-kuma/status endpoint (PascalCase on the wire). */
export interface IUptimeKumaStatusResponse {
    RetrievedAt: string;
    Monitors?: IUptimeKumaMonitorResponse[] | null;
}

export interface IUptimeKumaMonitorResponse {
    Id: number;
    Name: string;
    GroupName: string;
    IsUp: boolean | null;
    Uptime24Hours: number | null;
    History?: IUptimeKumaHeartbeatResponse[] | null;
}

export interface IUptimeKumaHeartbeatResponse {
    Status: number;
    Time: string | null;
    Ping: number | null;
    Message: string;
}
