import { Injectable } from '@angular/core';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { GameHub, GameUpdate } from './game-hub';

/** The push channel over SignalR (`/hubs/game`, GameHub.md). Same address in dev (proxy) and prod (same origin). */
@Injectable()
export class SignalRGameHub extends GameHub {
  private connection?: HubConnection;
  private readonly pushes = new Subject<GameUpdate>();

  readonly updates = this.pushes.asObservable();

  async connect(): Promise<void> {
    await this.close(); // a retry starts from a clean connection
    const connection = new HubConnectionBuilder().withUrl('/hubs/game').build();
    connection.on('GameUpdated', (update: GameUpdate) => this.pushes.next(update));
    await connection.start();
    this.connection = connection;
  }

  async join(gameId: string): Promise<void> {
    await this.connection?.invoke('JoinGame', gameId);
  }

  async leave(gameId: string): Promise<void> {
    await this.connection?.invoke('LeaveGame', gameId);
  }

  async close(): Promise<void> {
    const connection = this.connection;
    this.connection = undefined;
    await connection?.stop();
  }
}
