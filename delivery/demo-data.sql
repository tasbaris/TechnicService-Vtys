--
-- PostgreSQL database dump
--

\restrict Jf7zRAhGAYj1faHk77QsynChbkuxmKqqMwW8v4ZcJI4FMygRErrJJqQjeYOfRub

-- Dumped from database version 17.11 (Homebrew)
-- Dumped by pg_dump version 17.11 (Homebrew)

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Data for Name: AspNetRoles; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."AspNetRoles" VALUES ('b0b7eb11-5e25-4e9d-b0cd-33dff53a0076', 'Admin', 'ADMIN', '5958981d-b675-4d66-930c-9bfa9a9bf702');
INSERT INTO public."AspNetRoles" VALUES ('441b4cb6-e1b2-43f3-92b5-5cfa9dcfc8d6', 'Advisor', 'ADVISOR', 'c91214ff-905e-43e2-8b47-4e1345127394');
INSERT INTO public."AspNetRoles" VALUES ('28be654e-fd23-4d10-af75-4ec7cbcfbcfa', 'Technician', 'TECHNICIAN', '3167eb78-979e-4f8e-9b19-348bc24c0f2d');


--
-- Data for Name: AspNetRoleClaims; Type: TABLE DATA; Schema: public; Owner: -
--



--
-- Data for Name: AspNetUsers; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."AspNetUsers" VALUES ('acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'Barış', 'Yönetici', true, '2026-12-26 22:58:36.765763+03', 'admin@technicalservice.local', 'ADMIN@TECHNICALSERVICE.LOCAL', 'admin@technicalservice.local', 'ADMIN@TECHNICALSERVICE.LOCAL', true, 'AQAAAAIAAYagAAAAELYRIIeTnXbp+KZT9pozO4Bo9EJGluTvkbv+F8477mSPo7IKYOdZVwC8XM/1F3LDOA==', '3CTOSDTODXML3JPDHHSR5SYVPYBD7CTR', '245bc93f-cf9e-4081-a497-407ccfa44dad', NULL, false, false, NULL, true, 0);
INSERT INTO public."AspNetUsers" VALUES ('6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Ayşe', 'Danışman', true, '2026-12-26 22:58:36.937923+03', 'danisman@technicalservice.local', 'DANISMAN@TECHNICALSERVICE.LOCAL', 'danisman@technicalservice.local', 'DANISMAN@TECHNICALSERVICE.LOCAL', true, 'AQAAAAIAAYagAAAAEB5puKOtxFULNFBL5MRMRiQJAsQjOYYVjksDubjHYmTW/Z45u0MJdQliLZRMx4e/5g==', 'O7JJWUDJLVXAPEHHVJMO6YZB7TE5QFN5', '908c6165-69b1-4732-9b2e-fae77cd59b92', NULL, false, false, NULL, true, 0);
INSERT INTO public."AspNetUsers" VALUES ('0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Mehmet', 'Teknisyen', true, '2026-12-26 22:58:37.031204+03', 'teknisyen@technicalservice.local', 'TEKNISYEN@TECHNICALSERVICE.LOCAL', 'teknisyen@technicalservice.local', 'TEKNISYEN@TECHNICALSERVICE.LOCAL', true, 'AQAAAAIAAYagAAAAELUSMCDh61HhIsxbRk/QRbvajcUP7aKjFw6ZU6VvzZfWQ2gTXiSJO306sUhJYQoLDQ==', 'ZIQJASMC42BGYUQJLWOZNHEGQB7ODIHC', '08892c58-fa65-4d9e-abc2-14725a5c354e', NULL, false, false, NULL, true, 0);


--
-- Data for Name: AspNetUserClaims; Type: TABLE DATA; Schema: public; Owner: -
--



--
-- Data for Name: AspNetUserLogins; Type: TABLE DATA; Schema: public; Owner: -
--



--
-- Data for Name: AspNetUserRoles; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."AspNetUserRoles" VALUES ('acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'b0b7eb11-5e25-4e9d-b0cd-33dff53a0076');
INSERT INTO public."AspNetUserRoles" VALUES ('6ce2f9bd-84e3-464b-b6c1-84ba39aba470', '441b4cb6-e1b2-43f3-92b5-5cfa9dcfc8d6');
INSERT INTO public."AspNetUserRoles" VALUES ('0547dcc5-8a2c-4549-b94e-dce7ad39ee97', '28be654e-fd23-4d10-af75-4ec7cbcfbcfa');


--
-- Data for Name: AspNetUserTokens; Type: TABLE DATA; Schema: public; Owner: -
--



--
-- Data for Name: Customers; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."Customers" VALUES (1, 'Ahmet', 'Yılmaz', '05321000001', 'ahmet.yilmaz@example.com', true, '2026-12-22 22:58:37.209149+03');
INSERT INTO public."Customers" VALUES (2, 'Zeynep', 'Kaya', '05331000002', 'zeynep.kaya@example.com', true, '2026-12-22 22:58:37.209149+03');
INSERT INTO public."Customers" VALUES (3, 'Emre', 'Demir', '05351000003', 'emre.demir@example.com', true, '2026-12-22 22:58:37.209149+03');


--
-- Data for Name: Devices; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."Devices" VALUES (1, 1, 'Akıllı Telefon', 'Apple', 'iPhone 14', 'SN-IP14-2026-0001', true, '2026-12-22 22:58:37.209149+03');
INSERT INTO public."Devices" VALUES (2, 2, 'Dizüstü Bilgisayar', 'Lenovo', 'ThinkPad T14 Gen 4', 'SN-TP14-2026-0002', true, '2026-12-22 22:58:37.209149+03');
INSERT INTO public."Devices" VALUES (3, 3, 'Dizüstü Bilgisayar', 'Apple', 'MacBook Air M2', 'SN-MBA-2026-0003', true, '2026-12-22 22:58:37.209149+03');


--
-- Data for Name: OperationTypes; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."OperationTypes" VALUES (1, 'Arıza Tespiti ve Genel Bakım', 'Donanım/yazılım arıza tespiti, temizlik ve termal bakım işlemi.', 450.00, true, '2026-12-26 22:58:37.117993+03');
INSERT INTO public."OperationTypes" VALUES (2, 'Ekran Değişimi İşçiliği', 'Hasarlı ekran sökümü, yeni panel montajı ve görüntü testi.', 1200.00, true, '2026-12-26 22:58:37.117993+03');
INSERT INTO public."OperationTypes" VALUES (3, 'Batarya Değişimi İşçiliği', 'Eski batarya sökümü, yeni batarya montajı ve şarj testi.', 600.00, true, '2026-12-26 22:58:37.117993+03');
INSERT INTO public."OperationTypes" VALUES (4, 'Anakart Onarımı', 'Mikro lehimleme, devre ölçümü ve anakart bileşen onarımı.', 2500.00, true, '2026-12-26 22:58:37.117993+03');


--
-- Data for Name: ServiceOrders; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."ServiceOrders" VALUES (1, 'SRV-000001', 1, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Pil çabuk bitiyor ve cihaz %20 seviyesinde aniden kapanıyor.', 'Batarya sağlığı %68 seviyesine düşmüş. Orijinal batarya değişimi yapılarak şarj ve yük testleri başarıyla tamamlandı.', NULL, 'Delivered', '2026-12-23 22:58:37.275331+03', '2026-12-24 22:58:37.275331+03', '2026-12-25 22:58:37.275331+03', NULL);
INSERT INTO public."ServiceOrders" VALUES (2, 'SRV-000002', 2, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Cihaz yoğun yük altında aşırı ısınıyor ve fan yüksek ses çıkarıyor.', 'Soğutma bloğu tozlanmış ve termal macun kurumuş. Detaylı temizlik ve termal bakım uygulanıyor.', NULL, 'Repairing', '2026-12-25 22:58:37.275331+03', NULL, NULL, NULL);
INSERT INTO public."ServiceOrders" VALUES (3, 'SRV-000003', 3, NULL, '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'USB-C portlarından biri şarj almıyor ve harici disk bağlantısı kopuyor.', NULL, NULL, 'Accepted', '2026-12-26 18:58:37.275331+03', NULL, NULL, NULL);


--
-- Data for Name: SpareParts; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."SpareParts" VALUES (2, 'PRT-SCR-IP14', 'iPhone 14 OLED Ekran', 6800.00, 2, 3, true, '2026-12-21 22:58:37.164591+03');
INSERT INTO public."SpareParts" VALUES (3, 'PRT-SSD-512', '512 GB NVMe M.2 SSD', 1950.00, 8, 2, true, '2026-12-21 22:58:37.164591+03');
INSERT INTO public."SpareParts" VALUES (4, 'PRT-FAN-TP14', 'Lenovo ThinkPad T14 Soğutma Fanı', 1150.00, 1, 2, true, '2026-12-21 22:58:37.164591+03');
INSERT INTO public."SpareParts" VALUES (1, 'PRT-BAT-IP14', 'iPhone 14 Orijinal Batarya', 2400.00, 5, 3, true, '2026-12-21 22:58:37.164591+03');


--
-- Data for Name: PartUsages; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."PartUsages" VALUES (1, 1, 1, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 1, 2400.00, '2026-12-24 20:58:37.275331+03');


--
-- Data for Name: ServiceOperations; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."ServiceOperations" VALUES (1, 1, 3, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Eski batarya sökülüp orijinal batarya montajı ve kalibrasyon testi yapıldı.', 600.00, '2026-12-24 20:58:37.275331+03');
INSERT INTO public."ServiceOperations" VALUES (2, 2, 1, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Fan ve soğutma kanalları temizlendi, termal macun yenilendi.', 450.00, '2026-12-26 10:58:37.275331+03');


--
-- Data for Name: ServiceStatusHistories; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."ServiceStatusHistories" VALUES (1, 1, NULL, 'Accepted', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Servis kaydı oluşturuldu.', '2026-12-23 22:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (2, 1, 'Accepted', 'Inspecting', '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Cihaz teknik incelemeye alındı.', '2026-12-24 00:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (3, 1, 'Inspecting', 'Repairing', '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Batarya değişimi için onarım başlatıldı.', '2026-12-24 19:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (4, 1, 'Repairing', 'Completed', '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Onarım ve test süreçleri tamamlandı.', '2026-12-24 22:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (5, 1, 'Completed', 'Delivered', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Cihaz müşteriye teslim edildi.', '2026-12-25 22:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (6, 2, NULL, 'Accepted', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Servis kaydı oluşturuldu.', '2026-12-25 22:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (7, 2, 'Accepted', 'Inspecting', '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Sıcaklık ve fan kontrolü başlatıldı.', '2026-12-26 04:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (8, 2, 'Inspecting', 'Repairing', '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'Genel bakım ve soğutma onarımına geçildi.', '2026-12-26 10:58:37.275331+03');
INSERT INTO public."ServiceStatusHistories" VALUES (9, 3, NULL, 'Accepted', '6ce2f9bd-84e3-464b-b6c1-84ba39aba470', 'Servis kaydı oluşturuldu, teknisyen ataması bekleniyor.', '2026-12-26 18:58:37.275331+03');


--
-- Data for Name: StockMovements; Type: TABLE DATA; Schema: public; Owner: -
--

INSERT INTO public."StockMovements" VALUES (1, 1, NULL, 'StockIn', 6, 'acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'Başlangıç stok girişi', '2026-12-21 22:58:37.164591+03');
INSERT INTO public."StockMovements" VALUES (2, 2, NULL, 'StockIn', 2, 'acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'Başlangıç stok girişi', '2026-12-21 22:58:37.164591+03');
INSERT INTO public."StockMovements" VALUES (3, 3, NULL, 'StockIn', 8, 'acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'Başlangıç stok girişi', '2026-12-21 22:58:37.164591+03');
INSERT INTO public."StockMovements" VALUES (4, 4, NULL, 'StockIn', 1, 'acf5fc3f-11d4-4aa4-b4bc-9d04782b0f7f', 'Başlangıç stok girişi', '2026-12-21 22:58:37.164591+03');
INSERT INTO public."StockMovements" VALUES (5, 1, 1, 'PartUsage', -1, '0547dcc5-8a2c-4549-b94e-dce7ad39ee97', 'SRV-000001 servis kaydında parça kullanımı', '2026-12-24 20:58:37.275331+03');


--
-- Name: AspNetRoleClaims_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."AspNetRoleClaims_Id_seq"', 1, false);


--
-- Name: AspNetUserClaims_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."AspNetUserClaims_Id_seq"', 1, false);


--
-- Name: Customers_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."Customers_Id_seq"', 3, true);


--
-- Name: Devices_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."Devices_Id_seq"', 3, true);


--
-- Name: OperationTypes_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."OperationTypes_Id_seq"', 4, true);


--
-- Name: PartUsages_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."PartUsages_Id_seq"', 1, true);


--
-- Name: ServiceOperations_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."ServiceOperations_Id_seq"', 2, true);


--
-- Name: ServiceOrders_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."ServiceOrders_Id_seq"', 3, true);


--
-- Name: ServiceStatusHistories_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."ServiceStatusHistories_Id_seq"', 9, true);


--
-- Name: SpareParts_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."SpareParts_Id_seq"', 4, true);


--
-- Name: StockMovements_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public."StockMovements_Id_seq"', 5, true);


--
-- Name: service_order_number_seq; Type: SEQUENCE SET; Schema: public; Owner: -
--

SELECT pg_catalog.setval('public.service_order_number_seq', 3, true);


--
-- PostgreSQL database dump complete
--

\unrestrict Jf7zRAhGAYj1faHk77QsynChbkuxmKqqMwW8v4ZcJI4FMygRErrJJqQjeYOfRub
