CREATE TABLE remote_connections (id INTEGER PRIMARY KEY, kind TEXT, host TEXT, user TEXT, port INTEGER) STRICT;
CREATE TABLE workspaces (workspace_id INTEGER PRIMARY KEY, paths, remote_connection_id INTEGER);

INSERT INTO remote_connections VALUES
    (1, 'ssh', 'devbox', 'alice', 2202), (2, 'ssh', 'buildbox', NULL, NULL),
    (3, 'ssh', NULL, 'bob', NULL), (4, 'wsl', 'Ubuntu', NULL, NULL),
    (5, 'ssh', 'devbox', 'bob', 0);
INSERT INTO workspaces (paths, remote_connection_id) VALUES
    ('C:\\Work\\CamelCASE\\', NULL), ('C:\Work\CamelCASE', NULL),
    ('/home/me/Foo & Bar', 4), ('/mnt/c/Some Path', NULL),
    ('/home/me/Remote One', 1), ('/home/me/Remote One', 2),
    ('/srv/MIXed', 2), ('/home/me/no-host', 3), ('C:\', NULL),
    ('\\server\share\', NULL), ('C:\Users\équipe\CAFÉ', NULL),
    ('C:\dev\.hidden', NULL), ('C:\dev\folder\.', NULL), ('/srv/user-only', 5),
    ('/opt/data', NULL), ('C:\parentA\shared', NULL), ('D:\parentB\SHARED', NULL),
    ('C:\dev\dupe ', NULL), ('C:\dev\dupe', NULL), ('/srv/other;one', 1),
    ('', NULL), (NULL, NULL), (x'0041', NULL), (1234, NULL);
