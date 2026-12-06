package com.android.oldbili.retro.util;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.ThreadFactory;

/** Bounded pool instead of new Thread per request. */
public final class Threads {
    private static final ExecutorService POOL = Executors.newFixedThreadPool(4,
            new ThreadFactory() {
                @Override
                public Thread newThread(Runnable r) {
                    Thread t = new Thread(r, "obr-net");
                    t.setDaemon(true);
                    return t;
                }
            });

    private Threads() {
    }

    public static void submit(Runnable r) {
        POOL.execute(r);
    }
}
