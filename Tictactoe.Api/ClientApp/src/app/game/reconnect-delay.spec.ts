import { reconnectDelayMs } from './reconnect-delay';

// docs/acceptance-criteria/GameReconnect.md GR-4: the wait before each reconnect attempt, on its own.
describe('Reconnect delay', () => {
  const noJitter = (): number => 0;
  const mostJitter = (): number => 0.999999;

  it('GR-4 grows from 0.5 s and doubles each attempt up to 5 s, then stays there', () => {
    const waits = [1, 2, 3, 4, 5, 6, 7, 20].map((attempt) => reconnectDelayMs(attempt, noJitter));

    expect(waits).toEqual([500, 1000, 2000, 4000, 5000, 5000, 5000, 5000]);
  });

  it('GR-4 the random part only makes a wait shorter, by up to 20 %', () => {
    for (const attempt of [1, 2, 3, 4, 5, 9]) {
      const plain = reconnectDelayMs(attempt, noJitter);
      const shortest = reconnectDelayMs(attempt, mostJitter);

      expect(shortest).toBeLessThan(plain);
      expect(shortest).toBeGreaterThanOrEqual(plain * 0.8);
    }
  });

  it('GR-4 5 s is a hard maximum, however many attempts and whatever the random draw', () => {
    for (let attempt = 1; attempt <= 1000; attempt += 37) {
      for (const random of [0, 0.25, 0.5, 0.999999]) {
        const wait = reconnectDelayMs(attempt, () => random);
        expect(wait).toBeLessThanOrEqual(5000);
        expect(wait).toBeGreaterThan(0);
      }
    }
  });

  it('GR-4 uses real randomness when none is given, always within the 80 % – 100 % band', () => {
    for (let i = 0; i < 50; i++) {
      const wait = reconnectDelayMs(3);

      expect(wait).toBeGreaterThanOrEqual(1600);
      expect(wait).toBeLessThanOrEqual(2000);
    }
  });
});
