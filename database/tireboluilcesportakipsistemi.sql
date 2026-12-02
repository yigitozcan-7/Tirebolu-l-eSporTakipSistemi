-- phpMyAdmin SQL Dump
-- version 5.2.3
-- https://www.phpmyadmin.net/
--
-- Anamakine: 127.0.0.1
-- Üretim Zamanı: 02 Ara 2026, 13:34:17
-- Sunucu sürümü: 10.11.16-MariaDB
-- PHP Sürümü: 8.3.36

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Veritabanı: `tireboluilcesportakipsistemi`
--

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `api_providers`
--

CREATE TABLE `api_providers` (
  `id` int(11) NOT NULL,
  `saglayici_adi` varchar(100) NOT NULL,
  `kategori` varchar(60) NOT NULL DEFAULT 'weather',
  `base_url` varchar(255) NOT NULL,
  `endpoint` varchar(255) DEFAULT NULL,
  `http_method` enum('GET','POST') NOT NULL DEFAULT 'GET',
  `api_key` varchar(255) DEFAULT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 0,
  `guncelleme_tarihi` timestamp NULL DEFAULT current_timestamp() ON UPDATE current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `api_providers`
--

INSERT INTO `api_providers` (`id`, `saglayici_adi`, `kategori`, `base_url`, `endpoint`, `http_method`, `api_key`, `aktif_mi`, `guncelleme_tarihi`) VALUES
(1, 'Open-Meteo', 'weather', 'https://api.open-meteo.com', '/v1/forecast', 'GET', NULL, 1, '2026-12-01 12:33:32');

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `appointments`
--

CREATE TABLE `appointments` (
  `id` int(11) NOT NULL,
  `user_id` int(11) NOT NULL,
  `branch_id` int(11) NOT NULL,
  `course_id` int(11) DEFAULT NULL,
  `randevu_tarihi` datetime NOT NULL,
  `durum` enum('bekliyor','onaylandi','iptal') NOT NULL DEFAULT 'bekliyor',
  `not_aciklama` varchar(255) DEFAULT NULL,
  `olusturma_tarihi` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `appointments`
--

INSERT INTO `appointments` (`id`, `user_id`, `branch_id`, `course_id`, `randevu_tarihi`, `durum`, `not_aciklama`, `olusturma_tarihi`) VALUES
(1, 2, 6, 4, '2026-12-03 15:22:52', 'onaylandi', 'İlk ölçüm ve salon girişi', '2026-12-02 12:22:52');

--
-- Tetikleyiciler `appointments`
--
DELIMITER $$
CREATE TRIGGER `trg_randevu_cakisma_engeli` BEFORE INSERT ON `appointments` FOR EACH ROW BEGIN
    DECLARE cakisma_sayisi INT;
    SELECT COUNT(*) INTO cakisma_sayisi
    FROM appointments
    WHERE branch_id = NEW.branch_id
      AND randevu_tarihi = NEW.randevu_tarihi
      AND durum != 'iptal';

    IF cakisma_sayisi > 0 THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Bu brans icin secilen tarih ve saatte zaten aktif bir randevu bulunuyor.';
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `audit_logs`
--

CREATE TABLE `audit_logs` (
  `id` int(11) NOT NULL,
  `user_id` int(11) DEFAULT NULL,
  `modul` varchar(60) NOT NULL,
  `islem` varchar(120) NOT NULL,
  `detay` text DEFAULT NULL,
  `tarih` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `audit_logs`
--

INSERT INTO `audit_logs` (`id`, `user_id`, `modul`, `islem`, `detay`, `tarih`) VALUES
(1, 2, 'auth', 'Kayıt', 'yigitozcan852@gmail.com', '2026-12-01 13:29:16'),
(2, NULL, 'auth', 'Başarısız giriş', 'o251314021@giresun.edu.tr', '2026-12-02 12:19:54'),
(3, 2, 'auth', 'Giriş', NULL, '2026-12-02 12:20:21'),
(4, NULL, 'stok_otomasyon', 'Kritik Stok Uyarısı', '12 Oz Boks Eldiveni kritik seviyenin altına düştü. Kalan adet: 4', '2026-12-02 12:22:52');

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `automations`
--

CREATE TABLE `automations` (
  `id` int(11) NOT NULL,
  `kural_adi` varchar(120) NOT NULL,
  `tetikleyici` varchar(80) NOT NULL,
  `kosul_ifadesi` varchar(255) DEFAULT NULL,
  `aksiyon` varchar(120) NOT NULL,
  `api_provider_id` int(11) DEFAULT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1,
  `olusturma_tarihi` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `automations`
--

INSERT INTO `automations` (`id`, `kural_adi`, `tetikleyici`, `kosul_ifadesi`, `aksiyon`, `api_provider_id`, `aktif_mi`, `olusturma_tarihi`) VALUES
(1, 'Kritik stok uyarısı', 'stok_guncelleme', 'adet <= kritik_sinir', 'admine_bildirim', NULL, 1, '2026-12-01 12:33:32');

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `branches`
--

CREATE TABLE `branches` (
  `id` int(11) NOT NULL,
  `ad` varchar(80) NOT NULL,
  `aciklama` varchar(255) DEFAULT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `branches`
--

INSERT INTO `branches` (`id`, `ad`, `aciklama`, `aktif_mi`) VALUES
(1, 'Voleybol', 'Voleybol kursları ve maçları', 1),
(2, 'Futbol', 'Futbol kursları ve maçları', 1),
(3, 'Boks', 'Boks antrenmanları ve kursları', 1),
(4, 'Tekvando', 'Tekvando kursları', 1),
(5, 'Karate', 'Karate kursları', 1),
(6, 'Fitness', 'Fitness ve kondisyon salonu', 1);

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `courses`
--

CREATE TABLE `courses` (
  `id` int(11) NOT NULL,
  `branch_id` int(11) NOT NULL,
  `kurs_adi` varchar(120) NOT NULL,
  `egitmen_adi` varchar(100) DEFAULT NULL,
  `kontenjan` int(11) NOT NULL DEFAULT 20,
  `gun_saat` varchar(100) DEFAULT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `courses`
--

INSERT INTO `courses` (`id`, `branch_id`, `kurs_adi`, `egitmen_adi`, `kontenjan`, `gun_saat`, `aktif_mi`) VALUES
(1, 1, 'Gençler Voleybol Gelişim', 'Ahmet Yılmaz', 24, 'Pazartesi - Çarşamba 17:00', 1),
(2, 2, 'U-16 Futbol Akademi', 'Mehmet Kaya', 30, 'Salı - Perşembe 16:30', 1),
(3, 3, 'Temel Boks ve Kondisyon', 'Burak Demir', 16, 'Cumartesi - Pazar 14:00', 1),
(4, 6, 'Akşam Fitness Grubu', 'Selin Arslan', 20, 'Hafta İçi Her Gün 19:00', 1);

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `course_enrollments`
--

CREATE TABLE `course_enrollments` (
  `id` int(11) NOT NULL,
  `course_id` int(11) NOT NULL,
  `user_id` int(11) NOT NULL,
  `kayit_tarihi` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tetikleyiciler `course_enrollments`
--
DELIMITER $$
CREATE TRIGGER `trg_kurs_kontenjan_kontrol` BEFORE INSERT ON `course_enrollments` FOR EACH ROW BEGIN
    DECLARE mevcut_kayit INT;
    DECLARE max_kontenjan INT;

    SELECT COUNT(*) INTO mevcut_kayit
    FROM course_enrollments
    WHERE course_id = NEW.course_id;

    SELECT kontenjan INTO max_kontenjan
    FROM courses
    WHERE id = NEW.course_id;

    IF mevcut_kayit >= max_kontenjan THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Kurs kontenjani dolmustur, yeni kayit alinamamaktadir.';
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `matches`
--

CREATE TABLE `matches` (
  `id` int(11) NOT NULL,
  `branch_id` int(11) NOT NULL,
  `ev_sahibi_id` int(11) NOT NULL,
  `deplasman_id` int(11) NOT NULL,
  `mac_tarihi` datetime NOT NULL,
  `saha_veya_salon` varchar(120) DEFAULT NULL,
  `skor` varchar(30) DEFAULT NULL,
  `durum` enum('planlandi','tamamlandi','ertelendi') NOT NULL DEFAULT 'planlandi'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `matches`
--

INSERT INTO `matches` (`id`, `branch_id`, `ev_sahibi_id`, `deplasman_id`, `mac_tarihi`, `saha_veya_salon`, `skor`, `durum`) VALUES
(1, 1, 1, 2, '2026-12-05 15:22:52', 'Tirebolu Kapalı Spor Salonu', NULL, 'planlandi'),
(2, 2, 3, 4, '2026-12-07 15:22:52', 'Tirebolu İlçe Stadı', NULL, 'planlandi');

--
-- Tetikleyiciler `matches`
--
DELIMITER $$
CREATE TRIGGER `trg_mac_takim_kontrol` BEFORE INSERT ON `matches` FOR EACH ROW BEGIN
    IF NEW.ev_sahibi_id = NEW.deplasman_id THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Ev sahibi ve deplasman takimi ayni olamaz.';
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `role_change_requests`
--

CREATE TABLE `role_change_requests` (
  `id` int(11) NOT NULL,
  `target_user_id` int(11) NOT NULL,
  `eski_rol` enum('admin','user') NOT NULL,
  `yeni_rol` enum('admin','user') NOT NULL,
  `isteyen_user_id` int(11) NOT NULL,
  `onaylayan_user_id` int(11) DEFAULT NULL,
  `durum` enum('bekliyor','onaylandi','reddedildi') NOT NULL DEFAULT 'bekliyor',
  `not_aciklama` varchar(255) DEFAULT NULL,
  `olusturma_tarihi` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `stock_items`
--

CREATE TABLE `stock_items` (
  `id` int(11) NOT NULL,
  `urun_adi` varchar(120) NOT NULL,
  `kategori` varchar(80) DEFAULT NULL,
  `adet` int(11) NOT NULL DEFAULT 0,
  `kritik_sinir` int(11) NOT NULL DEFAULT 5,
  `guncelleme_tarihi` timestamp NULL DEFAULT current_timestamp() ON UPDATE current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `stock_items`
--

INSERT INTO `stock_items` (`id`, `urun_adi`, `kategori`, `adet`, `kritik_sinir`, `guncelleme_tarihi`) VALUES
(1, 'Mikasa Voleybol Topu', 'Top', 18, 5, '2026-12-02 12:22:52'),
(2, 'FIFA Onaylı Futbol Topu', 'Top', 15, 5, '2026-12-02 12:22:52'),
(3, '12 Oz Boks Eldiveni', 'Koruyucu Ekipman', 4, 5, '2026-12-02 12:22:52'),
(4, 'Antrenman Hunisi (Set)', 'Antrenman', 12, 3, '2026-12-02 12:22:52');

--
-- Tetikleyiciler `stock_items`
--
DELIMITER $$
CREATE TRIGGER `trg_kritik_stok_uyarisi` AFTER UPDATE ON `stock_items` FOR EACH ROW BEGIN
    IF NEW.adet <= NEW.kritik_sinir AND OLD.adet > NEW.kritik_sinir THEN
        INSERT INTO audit_logs (user_id, modul, islem, detay)
        VALUES (
            NULL,
            'stok_otomasyon',
            'Kritik Stok Uyarısı',
            CONCAT(NEW.urun_adi, ' kritik seviyenin altına düştü. Kalan adet: ', NEW.adet)
        );
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `stock_movements`
--

CREATE TABLE `stock_movements` (
  `id` int(11) NOT NULL,
  `stock_item_id` int(11) NOT NULL,
  `hareket_tipi` enum('giris','cikis') NOT NULL,
  `miktar` int(11) NOT NULL,
  `aciklama` varchar(255) DEFAULT NULL,
  `tarih` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `stock_movements`
--

INSERT INTO `stock_movements` (`id`, `stock_item_id`, `hareket_tipi`, `miktar`, `aciklama`, `tarih`) VALUES
(1, 1, 'cikis', 2, 'Voleybol antrenmanı için salona verildi', '2026-12-02 12:22:52'),
(2, 3, 'cikis', 3, 'Yeni başlayan boks grubuna dağıtıldı', '2026-12-02 12:22:52');

--
-- Tetikleyiciler `stock_movements`
--
DELIMITER $$
CREATE TRIGGER `trg_stok_hareket_oncesi` BEFORE INSERT ON `stock_movements` FOR EACH ROW BEGIN
    DECLARE mevcut_adet INT;
    IF NEW.hareket_tipi = 'cikis' THEN
        SELECT adet INTO mevcut_adet FROM stock_items WHERE id = NEW.stock_item_id;
        IF mevcut_adet < NEW.miktar THEN
            SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Yetersiz stok! Depodaki adetten fazla cikis yapilamaz.';
        END IF;
    END IF;
END
$$
DELIMITER ;
DELIMITER $$
CREATE TRIGGER `trg_stok_hareket_sonrasi` AFTER INSERT ON `stock_movements` FOR EACH ROW BEGIN
    IF NEW.hareket_tipi = 'giris' THEN
        UPDATE stock_items
        SET adet = adet + NEW.miktar
        WHERE id = NEW.stock_item_id;
    ELSEIF NEW.hareket_tipi = 'cikis' THEN
        UPDATE stock_items
        SET adet = adet - NEW.miktar
        WHERE id = NEW.stock_item_id;
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `teams`
--

CREATE TABLE `teams` (
  `id` int(11) NOT NULL,
  `branch_id` int(11) NOT NULL,
  `takim_adi` varchar(120) NOT NULL,
  `antrenor` varchar(100) DEFAULT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `teams`
--

INSERT INTO `teams` (`id`, `branch_id`, `takim_adi`, `antrenor`, `aktif_mi`) VALUES
(1, 1, 'Tirebolu Gençlik Voleybol A', 'Ahmet Yılmaz', 1),
(2, 1, 'Tirebolu Yıldızlar Voleybol', 'Zeynep Çelik', 1),
(3, 2, 'Tirebolu Spor U-17', 'Mehmet Kaya', 1),
(4, 2, 'Doğankent Gençlik Spor', 'Caner Aydın', 1);

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `team_members`
--

CREATE TABLE `team_members` (
  `id` int(11) NOT NULL,
  `team_id` int(11) NOT NULL,
  `ad_soyad` varchar(100) NOT NULL,
  `forma_no` int(11) DEFAULT NULL,
  `pozisyon` varchar(60) DEFAULT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `team_members`
--

INSERT INTO `team_members` (`id`, `team_id`, `ad_soyad`, `forma_no`, `pozisyon`) VALUES
(1, 1, 'Ece Yıldız', 10, 'Smaçör'),
(2, 1, 'Deniz Şahin', 4, 'Pasör'),
(3, 3, 'Emre Öztürk', 9, 'Forvet'),
(4, 3, 'Kaan Aksoy', 1, 'Kaleci');

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `themes`
--

CREATE TABLE `themes` (
  `id` int(11) NOT NULL,
  `tema_adi` varchar(30) NOT NULL,
  `ana_renk` varchar(9) NOT NULL,
  `arka_plan_renk` varchar(9) NOT NULL,
  `yazi_renk` varchar(9) NOT NULL,
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `themes`
--

INSERT INTO `themes` (`id`, `tema_adi`, `ana_renk`, `arka_plan_renk`, `yazi_renk`, `aktif_mi`) VALUES
(1, 'light', '#1E88E5', '#FFFFFF', '#212121', 1),
(2, 'dark', '#90CAF9', '#121212', '#EEEEEE', 1),
(3, 'green', '#2E7D32', '#F1F8E9', '#1B5E20', 1);

-- --------------------------------------------------------

--
-- Tablo için tablo yapısı `users`
--

CREATE TABLE `users` (
  `id` int(11) NOT NULL,
  `ad_soyad` varchar(100) NOT NULL,
  `email` varchar(120) NOT NULL,
  `sifre_hash` varchar(255) NOT NULL,
  `rol` enum('admin','user') NOT NULL DEFAULT 'user',
  `tema_tercihi` varchar(30) NOT NULL DEFAULT 'light',
  `aktif_mi` tinyint(1) NOT NULL DEFAULT 1,
  `olusturma_tarihi` timestamp NULL DEFAULT current_timestamp()
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Tablo döküm verisi `users`
--

INSERT INTO `users` (`id`, `ad_soyad`, `email`, `sifre_hash`, `rol`, `tema_tercihi`, `aktif_mi`, `olusturma_tarihi`) VALUES
(1, 'Sistem Yöneticisi', 'admin@tirebolu.local', '$2a$11$oEJoPyGjPx46nUUC6uVHFOOJcVbdxTglEjSnVpGxaqgRvD7tXnfmy', 'admin', 'light', 1, '2026-12-01 13:26:18'),
(2, 'Yiğit Özcan', 'yigitozcan852@gmail.com', '$2a$11$3B7IIQqGs.crcMLzXzdoi.Ed9tD5y0hkkziPJSRK9/uwxA0uin3sa', 'user', 'dark', 1, '2026-12-01 13:29:16');

--
-- Dökümü yapılmış tablolar için indeksler
--

--
-- Tablo için indeksler `api_providers`
--
ALTER TABLE `api_providers`
  ADD PRIMARY KEY (`id`);

--
-- Tablo için indeksler `appointments`
--
ALTER TABLE `appointments`
  ADD PRIMARY KEY (`id`),
  ADD KEY `user_id` (`user_id`),
  ADD KEY `branch_id` (`branch_id`),
  ADD KEY `course_id` (`course_id`);

--
-- Tablo için indeksler `audit_logs`
--
ALTER TABLE `audit_logs`
  ADD PRIMARY KEY (`id`),
  ADD KEY `user_id` (`user_id`);

--
-- Tablo için indeksler `automations`
--
ALTER TABLE `automations`
  ADD PRIMARY KEY (`id`),
  ADD KEY `api_provider_id` (`api_provider_id`);

--
-- Tablo için indeksler `branches`
--
ALTER TABLE `branches`
  ADD PRIMARY KEY (`id`),
  ADD UNIQUE KEY `ad` (`ad`);

--
-- Tablo için indeksler `courses`
--
ALTER TABLE `courses`
  ADD PRIMARY KEY (`id`),
  ADD KEY `branch_id` (`branch_id`);

--
-- Tablo için indeksler `course_enrollments`
--
ALTER TABLE `course_enrollments`
  ADD PRIMARY KEY (`id`),
  ADD UNIQUE KEY `course_id` (`course_id`,`user_id`),
  ADD KEY `user_id` (`user_id`);

--
-- Tablo için indeksler `matches`
--
ALTER TABLE `matches`
  ADD PRIMARY KEY (`id`),
  ADD KEY `branch_id` (`branch_id`),
  ADD KEY `ev_sahibi_id` (`ev_sahibi_id`),
  ADD KEY `deplasman_id` (`deplasman_id`);

--
-- Tablo için indeksler `role_change_requests`
--
ALTER TABLE `role_change_requests`
  ADD PRIMARY KEY (`id`),
  ADD KEY `target_user_id` (`target_user_id`),
  ADD KEY `isteyen_user_id` (`isteyen_user_id`),
  ADD KEY `onaylayan_user_id` (`onaylayan_user_id`);

--
-- Tablo için indeksler `stock_items`
--
ALTER TABLE `stock_items`
  ADD PRIMARY KEY (`id`);

--
-- Tablo için indeksler `stock_movements`
--
ALTER TABLE `stock_movements`
  ADD PRIMARY KEY (`id`),
  ADD KEY `stock_item_id` (`stock_item_id`);

--
-- Tablo için indeksler `teams`
--
ALTER TABLE `teams`
  ADD PRIMARY KEY (`id`),
  ADD KEY `branch_id` (`branch_id`);

--
-- Tablo için indeksler `team_members`
--
ALTER TABLE `team_members`
  ADD PRIMARY KEY (`id`),
  ADD KEY `team_id` (`team_id`);

--
-- Tablo için indeksler `themes`
--
ALTER TABLE `themes`
  ADD PRIMARY KEY (`id`),
  ADD UNIQUE KEY `tema_adi` (`tema_adi`);

--
-- Tablo için indeksler `users`
--
ALTER TABLE `users`
  ADD PRIMARY KEY (`id`),
  ADD UNIQUE KEY `email` (`email`);

--
-- Dökümü yapılmış tablolar için AUTO_INCREMENT değeri
--

--
-- Tablo için AUTO_INCREMENT değeri `api_providers`
--
ALTER TABLE `api_providers`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2;

--
-- Tablo için AUTO_INCREMENT değeri `appointments`
--
ALTER TABLE `appointments`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2;

--
-- Tablo için AUTO_INCREMENT değeri `audit_logs`
--
ALTER TABLE `audit_logs`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=5;

--
-- Tablo için AUTO_INCREMENT değeri `automations`
--
ALTER TABLE `automations`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2;

--
-- Tablo için AUTO_INCREMENT değeri `branches`
--
ALTER TABLE `branches`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=7;

--
-- Tablo için AUTO_INCREMENT değeri `courses`
--
ALTER TABLE `courses`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=5;

--
-- Tablo için AUTO_INCREMENT değeri `course_enrollments`
--
ALTER TABLE `course_enrollments`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT;

--
-- Tablo için AUTO_INCREMENT değeri `matches`
--
ALTER TABLE `matches`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=3;

--
-- Tablo için AUTO_INCREMENT değeri `role_change_requests`
--
ALTER TABLE `role_change_requests`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT;

--
-- Tablo için AUTO_INCREMENT değeri `stock_items`
--
ALTER TABLE `stock_items`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=5;

--
-- Tablo için AUTO_INCREMENT değeri `stock_movements`
--
ALTER TABLE `stock_movements`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=3;

--
-- Tablo için AUTO_INCREMENT değeri `teams`
--
ALTER TABLE `teams`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=5;

--
-- Tablo için AUTO_INCREMENT değeri `team_members`
--
ALTER TABLE `team_members`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=5;

--
-- Tablo için AUTO_INCREMENT değeri `themes`
--
ALTER TABLE `themes`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=4;

--
-- Tablo için AUTO_INCREMENT değeri `users`
--
ALTER TABLE `users`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=3;

--
-- Dökümü yapılmış tablolar için kısıtlamalar
--

--
-- Tablo kısıtlamaları `appointments`
--
ALTER TABLE `appointments`
  ADD CONSTRAINT `appointments_ibfk_1` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`),
  ADD CONSTRAINT `appointments_ibfk_2` FOREIGN KEY (`branch_id`) REFERENCES `branches` (`id`),
  ADD CONSTRAINT `appointments_ibfk_3` FOREIGN KEY (`course_id`) REFERENCES `courses` (`id`);

--
-- Tablo kısıtlamaları `audit_logs`
--
ALTER TABLE `audit_logs`
  ADD CONSTRAINT `audit_logs_ibfk_1` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`);

--
-- Tablo kısıtlamaları `automations`
--
ALTER TABLE `automations`
  ADD CONSTRAINT `automations_ibfk_1` FOREIGN KEY (`api_provider_id`) REFERENCES `api_providers` (`id`);

--
-- Tablo kısıtlamaları `courses`
--
ALTER TABLE `courses`
  ADD CONSTRAINT `courses_ibfk_1` FOREIGN KEY (`branch_id`) REFERENCES `branches` (`id`);

--
-- Tablo kısıtlamaları `course_enrollments`
--
ALTER TABLE `course_enrollments`
  ADD CONSTRAINT `course_enrollments_ibfk_1` FOREIGN KEY (`course_id`) REFERENCES `courses` (`id`),
  ADD CONSTRAINT `course_enrollments_ibfk_2` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`);

--
-- Tablo kısıtlamaları `matches`
--
ALTER TABLE `matches`
  ADD CONSTRAINT `matches_ibfk_1` FOREIGN KEY (`branch_id`) REFERENCES `branches` (`id`),
  ADD CONSTRAINT `matches_ibfk_2` FOREIGN KEY (`ev_sahibi_id`) REFERENCES `teams` (`id`),
  ADD CONSTRAINT `matches_ibfk_3` FOREIGN KEY (`deplasman_id`) REFERENCES `teams` (`id`);

--
-- Tablo kısıtlamaları `role_change_requests`
--
ALTER TABLE `role_change_requests`
  ADD CONSTRAINT `role_change_requests_ibfk_1` FOREIGN KEY (`target_user_id`) REFERENCES `users` (`id`),
  ADD CONSTRAINT `role_change_requests_ibfk_2` FOREIGN KEY (`isteyen_user_id`) REFERENCES `users` (`id`),
  ADD CONSTRAINT `role_change_requests_ibfk_3` FOREIGN KEY (`onaylayan_user_id`) REFERENCES `users` (`id`);

--
-- Tablo kısıtlamaları `stock_movements`
--
ALTER TABLE `stock_movements`
  ADD CONSTRAINT `stock_movements_ibfk_1` FOREIGN KEY (`stock_item_id`) REFERENCES `stock_items` (`id`);

--
-- Tablo kısıtlamaları `teams`
--
ALTER TABLE `teams`
  ADD CONSTRAINT `teams_ibfk_1` FOREIGN KEY (`branch_id`) REFERENCES `branches` (`id`);

--
-- Tablo kısıtlamaları `team_members`
--
ALTER TABLE `team_members`
  ADD CONSTRAINT `team_members_ibfk_1` FOREIGN KEY (`team_id`) REFERENCES `teams` (`id`);
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
