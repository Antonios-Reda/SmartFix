import { useEffect, useRef, useState } from 'react';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { API_BASE_URL } from '@/api/client';

type Handlers = Record<string, (...args: never[]) => void>;

/**
 * Opens a SignalR connection (cookie authenticated, automatic reconnect) and binds handlers.
 * `enabled=false` tears the connection down (e.g. when the user logs out).
 */
export function useSignalR(hubPath: string, handlers: Handlers, enabled = true, onConnected?: (connection: HubConnection) => void | Promise<void>) {
  const [connected, setConnected] = useState(false);
  const connectionRef = useRef<HubConnection | null>(null);
  const handlersRef = useRef(handlers);
  const onConnectedRef = useRef(onConnected);
  handlersRef.current = handlers;
  onConnectedRef.current = onConnected;

  useEffect(() => {
    if (!enabled) return;
    const connection = new HubConnectionBuilder()
      .withUrl(`${API_BASE_URL}${hubPath}`, { withCredentials: true })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();
    connectionRef.current = connection;

    const names = Object.keys(handlersRef.current);
    for (const name of names) {
      connection.on(name, (...args: unknown[]) => {
        const handler = handlersRef.current[name] as ((...a: unknown[]) => void) | undefined;
        handler?.(...args);
      });
    }
    connection.onreconnected(() => {
      setConnected(true);
      void onConnectedRef.current?.(connection);
    });
    connection.onreconnecting(() => setConnected(false));
    connection.onclose(() => setConnected(false));

    let cancelled = false;
    connection
      .start()
      .then(async () => {
        if (cancelled) return;
        setConnected(true);
        await onConnectedRef.current?.(connection);
      })
      .catch(() => setConnected(false));

    return () => {
      cancelled = true;
      setConnected(false);
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop();
      connectionRef.current = null;
    };
  }, [hubPath, enabled]);

  return { connected, connection: connectionRef };
}
