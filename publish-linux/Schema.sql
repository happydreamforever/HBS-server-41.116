-- HBS auth schema (Phase 2)
-- Run once against the ubsdb database before starting the server with auth enabled.
-- AUTO_INCREMENT starts well above any legacy Saves/pp/*.json id so HTTP-registered
-- accounts never collide with pre-existing device accounts.

CREATE DATABASE IF NOT EXISTS ubsdb CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

USE ubsdb;

CREATE TABLE IF NOT EXISTS users (
    id            BIGINT       NOT NULL AUTO_INCREMENT,
    username      VARCHAR(64)  NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    pass_token    VARCHAR(64)  NOT NULL,
    created_at    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    last_login_at DATETIME     NULL,
    PRIMARY KEY (id),
    UNIQUE KEY uq_users_username (username)
) ENGINE=InnoDB AUTO_INCREMENT=100000 DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS player_saves (
    player_id   BIGINT   NOT NULL,
    avatar_json LONGTEXT NOT NULL,
    home_json   LONGTEXT NOT NULL,
    created_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id),
    CONSTRAINT fk_player_saves_user
        FOREIGN KEY (player_id) REFERENCES users(id)
        ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS avatars (
    player_id  BIGINT       NOT NULL,
    field_name VARCHAR(128) NOT NULL,
    field_json LONGTEXT     NOT NULL,
    created_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, field_name),
    CONSTRAINT fk_avatars_user
        FOREIGN KEY (player_id) REFERENCES users(id)
        ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS json_file_saves (
    file_path    VARCHAR(512) NOT NULL,
    json_content LONGTEXT     NOT NULL,
    created_at   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (file_path)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_buildings (
    player_id  BIGINT NOT NULL,
    slot_index INT    NOT NULL,
    data_id    INT    NULL,
    item_level INT    NULL,
    x          INT    NULL,
    y          INT    NULL,
    item_json  LONGTEXT NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, slot_index),
    CONSTRAINT fk_home_buildings_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_obstacles (
    player_id  BIGINT NOT NULL,
    slot_index INT    NOT NULL,
    data_id    INT    NULL,
    item_level INT    NULL,
    x          INT    NULL,
    y          INT    NULL,
    item_json  LONGTEXT NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, slot_index),
    CONSTRAINT fk_home_obstacles_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_traps (
    player_id  BIGINT NOT NULL,
    slot_index INT    NOT NULL,
    data_id    INT    NULL,
    item_level INT    NULL,
    x          INT    NULL,
    y          INT    NULL,
    item_json  LONGTEXT NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, slot_index),
    CONSTRAINT fk_home_traps_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_decos (
    player_id  BIGINT NOT NULL,
    slot_index INT    NOT NULL,
    data_id    INT    NULL,
    item_level INT    NULL,
    x          INT    NULL,
    y          INT    NULL,
    item_json  LONGTEXT NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, slot_index),
    CONSTRAINT fk_home_decos_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_resource_ships (
    player_id  BIGINT NOT NULL,
    slot_index INT    NOT NULL,
    data_id    INT    NULL,
    item_level INT    NULL,
    x          INT    NULL,
    y          INT    NULL,
    item_json  LONGTEXT NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, slot_index),
    CONSTRAINT fk_home_resource_ships_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS home_state (
    player_id  BIGINT       NOT NULL,
    field_name VARCHAR(128) NOT NULL,
    field_json LONGTEXT     NOT NULL,
    updated_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (player_id, field_name),
    CONSTRAINT fk_home_state_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS admin_chat_messages (
    id          BIGINT       NOT NULL AUTO_INCREMENT,
    player_id   BIGINT       NOT NULL,
    player_name VARCHAR(64)  NOT NULL DEFAULT 'Unknown',
    message     VARCHAR(512) NOT NULL,
    created_at  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    INDEX idx_player_id (player_id),
    INDEX idx_created_at (created_at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
