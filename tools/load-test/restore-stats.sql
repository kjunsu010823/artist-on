-- Only for the disposable load-test database, after loading its historical data and before API startup.
ANALYZE TABLE artist, training, `session`, gig_assignment, gig, agency, `release`, song,
    production, production_slot, unlocked_song, genre_session, artist_skill, mail, notification, login_history;
